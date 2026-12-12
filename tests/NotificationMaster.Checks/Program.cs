using System.Collections.Concurrent;
using System.Net;
using System.Numerics;
using NotificationMaster;

int checks = 0;
void Check(bool pass, string name)
{
    if(!pass) throw new Exception(name);
    checks++;
}

foreach(var paused in new[] { false, true })
foreach(var active in new[] { false, true })
foreach(var always in new[] { false, true })
{
    bool expected = paused ? false : active ? always : true;
    Check(MapFlagTracker.CanWatch(paused, active, always) == expected, "Focus and pause rules");
}

var tracker = new MapFlagTracker();
FlagAlert Step(float x, float y, bool cross = true) =>
    tracker.Observe(1, Vector2.Zero, new(x, y), 10, cross, 5);
Check(Step(-100,-100) == FlagAlert.None, "First sample establishes a baseline");
Check(Step(3,-100) == FlagAlert.None, "Axis tolerance suppresses jitter");
Check(Step(7,-100) == FlagAlert.CrossedX, "Crossing X");
Check(Step(7,-100) == FlagAlert.None, "No duplicate while stationary");
Check(Step(100,6) == FlagAlert.CrossedY, "Crossing Y");
Check(Step(-6,-6) == FlagAlert.Arrived, "Arrival takes precedence over both axes");
Check(Step(6,6) == FlagAlert.None, "Stay quiet inside radius");
Check(Step(50,50) == FlagAlert.None, "Exit rearms");
Check(Step(-50,-50,false) == FlagAlert.None, "Cross alerts off");
Check(Step(0,0) == FlagAlert.Arrived, "Arrival still fires");
tracker.Reset();
Check(Step(0,0) == FlagAlert.None, "Resume in range cannot replay arrival");
Check(Step(-500,-500) == FlagAlert.None, "Leaving radius is silent even on a crossing");
Check(Step(500,500) == FlagAlert.CrossedX, "At most one alert on a diagonal crossing");
Check(tracker.Observe(1, new(500,500), new(500,500), 10, true, 5) == FlagAlert.None, "Moving flag across player is silent");
Check(tracker.Observe(2, new(500,500), new(700,700), 10, true, 5) == FlagAlert.None, "Changing territory is silent");

async Task WaitFor(Func<bool> predicate)
{
    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
    while(!predicate()) await Task.Delay(5, timeout.Token);
}

// No network access. The first request deliberately blocks until the test releases it.
const string url = "https://example.invalid/";
var handler = new FakeHandler();
using(var delivery = new HttpDelivery(handler))
{
    Check(delivery.TryEnqueue(url+"first", "{}", 2), "First request accepted");
    await handler.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
    Check(delivery.TryEnqueue(url+"stale", "", 0), "Enqueue while response pending");
    delivery.DiscardPending();
    Check(delivery.TryEnqueue(url+"second", "name=value", 1), "Resume after pause");
    handler.Release.TrySetResult();
    await WaitFor(() => delivery.LastResult?.Contains("403") == true);
    Check(handler.Calls.SequenceEqual(new[]{"POST /first application/json {}", "POST /second application/x-www-form-urlencoded name=value"}), "Preserve order and body, suppress pre-pause backlog");
    Check(delivery.TryEnqueue("invalid URL", "", 0), "Bad URL cannot throw on caller");
    await WaitFor(() => delivery.LastResult?.Contains("Invalid URL") == true);
    Check(delivery.TryEnqueue(url+"after", "", 0), "Queue survives malformed input");
    await WaitFor(() => delivery.LastResult?.Contains("204") == true);
    Check(handler.Calls.Count == 3, "Bad URL never sent");
}
var stalled = new FakeHandler();
using(var delivery = new HttpDelivery(stalled))
{
    delivery.TryEnqueue(url+"first", "", 0);
    await stalled.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
    for(int i = 0; i < 64; i++) Check(delivery.TryEnqueue(url+"pending", "", 0), "Bounded queue");
    Check(!delivery.TryEnqueue(url+"overflow", "", 0) && delivery.Dropped == 1, "Backpressure reported without blocking");
    delivery.Dispose();
    await delivery.Completion.WaitAsync(TimeSpan.FromSeconds(5));
    Check(stalled.Calls.Count == 1 && !delivery.TryEnqueue(url, "", 0), "Unload cancels in-flight and queued work");
}

Console.WriteLine($"Passed {checks} map marker and offline delivery checks.");

sealed class FakeHandler : HttpMessageHandler
{
    public readonly TaskCompletionSource Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public readonly TaskCompletionSource Release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public readonly ConcurrentQueue<string> Calls = new();
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        string path = request.RequestUri.AbsolutePath;
        Calls.Enqueue($"{request.Method} {path} {request.Content.Headers.ContentType} {await request.Content.ReadAsStringAsync(token)}");
        if(path == "/first")
        {
            Started.TrySetResult();
            await Release.Task.WaitAsync(token);
        }
        return new HttpResponseMessage(path == "/second" ? HttpStatusCode.Forbidden : HttpStatusCode.NoContent);
    }
}
