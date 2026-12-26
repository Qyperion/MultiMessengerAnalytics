using MultiMessengerAnalytics.ConversationProvider.Models.Base;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;

/// <summary>One chat's stored pages, read for a single request. Positions count from the oldest message; the id
/// bounds rely on a chat's ids growing through the export, which the positions themselves do not.</summary>
internal sealed class ExportCorpusPages(
    ExportCorpusStore store, ExportCorpusChatKey chat, int messagesCount, CancellationToken cancellationToken)
{
    private const int PageSize = ExportCorpusKeys.MessagesPerPage;

    private readonly Dictionary<int, List<DtoMessage>> _readPages = [];

    private int PageCount => ExportCorpusKeys.PagesOf(messagesCount);

    /// <summary>Oldest first.</summary>
    public async Task<List<DtoMessage>> ReadRangeAsync(int start, int end)
    {
        var messages = new List<DtoMessage>(Math.Max(end - start, 0));
        for (var pageIndex = start / PageSize; pageIndex * PageSize < end; pageIndex++)
        {
            var page = await ReadPageAsync(pageIndex).ConfigureAwait(false);
            var pageStart = pageIndex * PageSize;
            var from = Math.Max(start - pageStart, 0);
            var to = Math.Min(end - pageStart, page.Count);
            if (to > from)
                messages.AddRange(page.GetRange(from, to - from));
        }

        return messages;
    }

    /// <summary>How many of the chat's messages carry an id not above <paramref name="messageNumber"/>.</summary>
    public async Task<int> CountUpToAsync(long messageNumber)
    {
        var pagesStartingAtOrBelow = 0;
        var pagesLeft = PageCount;
        while (pagesStartingAtOrBelow < pagesLeft)
        {
            var middle = (pagesStartingAtOrBelow + pagesLeft) / 2;
            var page = await ReadPageAsync(middle).ConfigureAwait(false);
            if (page.Count > 0 && NumberOf(page[0]) > messageNumber)
                pagesLeft = middle;
            else
                pagesStartingAtOrBelow = middle + 1;
        }

        if (pagesStartingAtOrBelow == 0)
            return 0;

        var boundaryPage = await ReadPageAsync(pagesStartingAtOrBelow - 1).ConfigureAwait(false);
        return ((pagesStartingAtOrBelow - 1) * PageSize) + boundaryPage.Count(message => NumberOf(message) <= messageNumber);
    }

    private async Task<List<DtoMessage>> ReadPageAsync(int pageIndex)
    {
        if (_readPages.TryGetValue(pageIndex, out var known))
            return known;

        // A read error surfaces as a missing row, so the caller's retry gets a second chance at it.
        var page = await store.ReadRequiredPageAsync(chat, pageIndex, cancellationToken).ConfigureAwait(false);
        _readPages[pageIndex] = page;
        return page;
    }

    private static long NumberOf(DtoMessage message) => ExportMessageNumbers.Of(message.MessageId) ?? long.MinValue;
}
