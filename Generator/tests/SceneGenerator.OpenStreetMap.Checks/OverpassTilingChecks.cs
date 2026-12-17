using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using SceneGenerator.OpenStreetMap;

/// <summary>Exercises the public provider with local, synthetic Overpass responses only.</summary>
internal static class OverpassTilingChecks
{
    private static readonly OsmImportOptions Small = new() { Latitude = 0, Longitude = 0, Length = 1000, Width = 1000 };
    private static readonly Uri FixturesEndpoint = new("https://overpass-fixture.invalid/api/interpreter");
    private const string Empty = """{"version":0.6,"elements":[]}""";
    private const string TimedOut = """{"elements":[],"remark":"runtime error: Query timed out"}""";

    public static async Task<int> RunAsync()
    {
        int count = 0;
        void Check(bool condition, string label)
        {
            if (!condition) throw new InvalidOperationException(label);
            count++;
        }

        var small = new FakeOverpass((_, _, _) => Reply(HttpStatusCode.OK, Empty));
        using (var client = new HttpClient(small))
        {
            var data = await Provider(client).LoadAsync(Small);
            Check(small.Boxes.Count == 1 && Near(small.Boxes[0], Small.GetQueryBounds()), "1 km still makes one request with the original bounds");
            Check(data.Json == Empty, "single response JSON is preserved without re-encoding");
        }

        var large = Small with { Length = 15000, Width = 15000 };
        List<GeographicBounds> expected = Grid(large.GetQueryBounds(), 3, 3);
        // Return a timeout if the bbox is larger than 5 km plus the proportional outer padding.
        // On the old implementation this rejects its first 7.5 km tile, not just a single 15 km request.
        double maxWidth = (expected[0].East - expected[0].West) * 1.01;
        double maxHeight = (expected[0].North - expected[0].South) * 1.01;
        var grid = new FakeOverpass(async (index, box, token) =>
        {
            await Task.Yield(); // Detect concurrent calls without relying on a delay.
            token.ThrowIfCancellationRequested();
            if (box.East - box.West > maxWidth || box.North - box.South > maxHeight)
                return Response(HttpStatusCode.GatewayTimeout, "");
            return Response(HttpStatusCode.OK, Buildings(index));
        });
        using (var client = new HttpClient(grid))
        {
            OsmImportDocument doc = await new OsmImportService(Provider(client)).LoadAsync(large);
            Check(grid.Boxes.Count == expected.Count && grid.Boxes.Zip(expected).All(p => Near(p.First, p.Second)),
                "15 km imports 9 equal contiguous bboxes, each exactly once in row-major order");
            Check(grid.MaxActive == 1, "Overpass requests run sequentially");
            var ids = doc.Buildings.Select(b => b.Id).ToHashSet();
            Check(doc.Buildings.Count == 11 && ids.SetEquals(new[] { "way/42", "relation/42" }.Concat(
                    Enumerable.Range(1, 9).Select(i => $"way/{100 + i}"))),
                "cross-tile duplicate ways and multipolygons merge, but equal numeric IDs with different types survive");
        }

        var medium = Small with { Length = 5000, Width = 5000 };
        List<GeographicBounds> children = Grid(medium.GetQueryBounds(), 2, 2);
        // Timeout diagnostics from both HTTP and valid JSON should cause one bounded split.
        foreach (var firstReply in new[] { (HttpStatusCode.GatewayTimeout, ""), (HttpStatusCode.OK, TimedOut) })
        {
            var fallback = new FakeOverpass((index, _, _) => index == 1
                ? Reply(firstReply.Item1, firstReply.Item2)
                : Reply(HttpStatusCode.OK, Empty));
            using var client = new HttpClient(fallback);
            var data = await Provider(client).LoadAsync(medium);
            Check(fallback.Boxes.Count == 5 && Near(fallback.Boxes[0], medium.GetQueryBounds()) &&
                fallback.Boxes.Skip(1).Zip(children).All(p => Near(p.First, p.Second)),
                $"timed-out 5 km tile retries exactly four children in row-major order ({firstReply.Item1})");
            using var parsed = JsonDocument.Parse(data.Json);
            Check(parsed.RootElement.GetProperty("elements").GetArrayLength() == 0, "successful fallback produces complete Overpass JSON");
        }

        var intermittent = new FakeOverpass((index, _, _) => index == 2 ? Reply(HttpStatusCode.GatewayTimeout, "")
            : Reply(HttpStatusCode.OK, Empty));
        using (var client = new HttpClient(intermittent))
        {
            await Provider(client).LoadAsync(large);
            GeographicBounds[] expanded = [..expected.Take(2), ..Grid(expected[1], 2, 2), ..expected.Skip(2)];
            Check(intermittent.Boxes.Count == 13 && intermittent.Boxes.Zip(expanded).All(p => Near(p.First, p.Second)),
                "in a 15 km import only the failed tile splits before proceeding with the remaining original tiles");
        }

        // If a child times out even after one child succeeded, fail the whole import; do not recurse or return partial data.
        var broken = new FakeOverpass((index, _, _) => index == 2 ? Reply(HttpStatusCode.OK, Buildings(index))
            : Reply(HttpStatusCode.GatewayTimeout, ""));
        using (var client = new HttpClient(broken))
        {
            await MustThrowAsync<IOException>(() => Provider(client).LoadAsync(medium), "failed child reports failure instead of partial success");
            Check(broken.Boxes.Count == 3 && Near(broken.Boxes[1], children[0]) && Near(broken.Boxes[2], children[1]),
                "failed child aborts immediately without deeper or later requests");
        }

        // Cancellation after a completed tile must not be mistaken for a request timeout.
        using (var cts = new CancellationTokenSource())
        {
            var secondStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var canceled = new FakeOverpass(async (index, _, token) =>
            {
                if (index == 1) return Response(HttpStatusCode.OK, Buildings(index));
                if (index == 2) secondStarted.TrySetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
                return Response(HttpStatusCode.OK, Empty);
            });
            using var client = new HttpClient(canceled);
            Task<OsmData> load = Provider(client).LoadAsync(large, cts.Token);
            try { await secondStarted.Task.WaitAsync(TimeSpan.FromSeconds(5)); }
            finally { cts.Cancel(); }
            await MustThrowAsync<OperationCanceledException>(() => load.WaitAsync(TimeSpan.FromSeconds(5)),
                "user cancellation propagates out of the import");
            Check(canceled.Boxes.Count == 2, "cancellation does not split a tile or fetch subsequent ones");
        }

        return count;
    }

    private static async Task MustThrowAsync<TException>(Func<Task> run, string label) where TException : Exception
    {
        try { await run(); }
        catch (TException) { return; }
        throw new InvalidOperationException(label);
    }

    private static OverpassDataProvider Provider(HttpClient client) => new(client, endpoint: FixturesEndpoint);

    private static Task<HttpResponseMessage> Reply(HttpStatusCode status, string json) =>
        Task.FromResult(Response(status, json));

    private static HttpResponseMessage Response(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json) };

    private static string Buildings(int tileIndex) => JsonSerializer.Serialize(new
    {
        elements = new object[]
        {
            new { type = "way", id = 42, tags = new { building = "yes" }, geometry = Ring(-.002, -.002) },
            new { type = "relation", id = 42, tags = new { type = "multipolygon", building = "yes" },
                members = new[] { new { type = "way", @ref = 43, role = "outer", geometry = Ring(.001, .001) } } },
            new { type = "way", id = 100 + tileIndex, tags = new { building = "yes" },
                geometry = Ring(.002 + tileIndex * .0002, -.002) }
        }
    });

    private static object[] Ring(double s, double w)
    {
        double n = s + .00008, e = w + .00008;
        return [new { lat = s, lon = w }, new { lat = s, lon = e }, new { lat = n, lon = e },
            new { lat = n, lon = w }, new { lat = s, lon = w }];
    }

    private static List<GeographicBounds> Grid(GeographicBounds area, int columns, int rows)
    {
        var result = new List<GeographicBounds>();
        double h = (area.North - area.South) / rows, w = (area.East - area.West) / columns;
        for (int row = 0; row < rows; row++)
        for (int column = 0; column < columns; column++)
            result.Add(new(area.South + row * h, area.West + column * w, area.South + (row + 1) * h, area.West + (column + 1) * w));
        return result;
    }

    private static bool Near(GeographicBounds a, GeographicBounds b) =>
        Math.Abs(a.South - b.South) < 1e-10 && Math.Abs(a.West - b.West) < 1e-10 &&
        Math.Abs(a.North - b.North) < 1e-10 && Math.Abs(a.East - b.East) < 1e-10;

    private sealed class FakeOverpass(Func<int, GeographicBounds, CancellationToken, Task<HttpResponseMessage>> reply)
        : HttpMessageHandler
    {
        private int _active;
        public List<GeographicBounds> Boxes { get; } = [];
        public int MaxActive { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            if (request.RequestUri != FixturesEndpoint || request.Method != HttpMethod.Post)
                throw new InvalidOperationException("Unexpected Overpass URL or HTTP method.");
            string form = await request.Content!.ReadAsStringAsync(token);
            string query = WebUtility.UrlDecode(form);
            var selectors = Regex.Matches(query, @"\(([-+0-9.eE]+),([-+0-9.eE]+),([-+0-9.eE]+),([-+0-9.eE]+)\)");
            if (!form.StartsWith("data=", StringComparison.Ordinal) || selectors.Count != 2 || selectors[0].Value != selectors[1].Value)
                throw new InvalidOperationException("Expected matching way and relation bbox in the Overpass form.");
            var match = selectors[0];
            double Field(int i) => double.Parse(match.Groups[i].Value, CultureInfo.InvariantCulture);
            var box = new GeographicBounds(Field(1), Field(2), Field(3), Field(4));
            int index;
            lock (Boxes)
            {
                Boxes.Add(box);
                index = Boxes.Count;
                MaxActive = Math.Max(MaxActive, ++_active);
            }

            try { return await reply(index, box, token); }
            finally { lock (Boxes) _active--; }
        }
    }
}
