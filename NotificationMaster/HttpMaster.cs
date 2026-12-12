using System.Net.Http;
using static NotificationMaster.Static;

namespace NotificationMaster;

internal sealed class HttpMaster : IDisposable
{
    private readonly HttpDelivery delivery = new(new HttpClientHandler());

    internal string LastResult => delivery.LastResult;
    internal int Dropped => delivery.Dropped;
    internal void DiscardPending() => delivery.DiscardPending();
    public void Dispose() => delivery.Dispose();

    internal bool DoRequests(List<HttpRequestElement> elements, string[][] replacements)
    {
        bool accepted = true;
        foreach(var e in elements)
        {
            string address = (e.URI ?? "").ReplaceAll(replacements, ReplaceType.URLEncode);
            string content = (e.Content ?? "").ReplaceAll(replacements, e.Type == 2 ? ReplaceType.JSON : ReplaceType.Normal);
            accepted &= delivery.TryEnqueue(address, content, e.Type);
        }
        return accepted;
    }
}
