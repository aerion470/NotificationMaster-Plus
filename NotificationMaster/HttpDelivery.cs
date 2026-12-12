using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace NotificationMaster;

// Never wait on the network from a frame callback. Snapshots keep queued work
// independent of later edits to the notification settings or incoming IPC list.
internal sealed class HttpDelivery : IDisposable
{
    private readonly record struct Job(string Address, string Body, int Type, int Generation);

    private readonly Channel<Job> pending = Channel.CreateBounded<Job>(new BoundedChannelOptions(64)
    {
        SingleReader = true,
        AllowSynchronousContinuations = false,
        FullMode = BoundedChannelFullMode.Wait,
    });
    private readonly HttpClient client;
    private int generation;
    private int dropped;
    private volatile bool disposed;
    private volatile string lastResult;

    internal string LastResult => lastResult;
    internal int Dropped => Volatile.Read(ref dropped);
    internal Task Completion { get; }

    internal HttpDelivery(HttpMessageHandler handler)
    {
        client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(10) };
        Completion = ProcessQueue();
    }

    internal bool TryEnqueue(string address, string body, int type)
    {
        if(disposed) return false;
        if(pending.Writer.TryWrite(new(address, body, type, Volatile.Read(ref generation)))) return true;
        Interlocked.Increment(ref dropped);
        return false;
    }

    internal void DiscardPending() => Interlocked.Increment(ref generation);

    private async Task ProcessQueue()
    {
        await foreach(var job in pending.Reader.ReadAllAsync().ConfigureAwait(false))
        {
            if(disposed) return;
            if(job.Generation != Volatile.Read(ref generation)) continue;
            try
            {
                var uri = new Uri(job.Address, UriKind.Absolute);
                using var request = new HttpRequestMessage(job.Type == 0 ? HttpMethod.Get : HttpMethod.Post, uri);
                if(uri.UserInfo.Length != 0)
                {
                    var basic = Convert.ToBase64String(Encoding.ASCII.GetBytes(uri.UserInfo));
                    request.Headers.Authorization = new AuthenticationHeaderValue("Basic", basic);
                }
                request.Content = new StringContent(job.Body);
                request.Content.Headers.ContentType = new MediaTypeHeaderValue(
                    job.Type == 2 ? "application/json" : "application/x-www-form-urlencoded");
                using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false);
                lastResult = response.IsSuccessStatusCode
                    ? $"Delivered (HTTP {(int)response.StatusCode})"
                    : $"Request failed (HTTP {(int)response.StatusCode})";
            }
            catch(OperationCanceledException) { lastResult = "Request timed out."; }
            catch(UriFormatException) { lastResult = "Invalid URL. Check the request address."; }
            catch(Exception ex)
            {
                // Exceptions can contain request data. Do not echo it in chat or logs.
                lastResult = $"Request failed ({ex.GetType().Name}).";
            }
        }
    }

    public void Dispose()
    {
        disposed = true;
        pending.Writer.TryComplete();
        client.Dispose();
    }
}
