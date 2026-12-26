using MultiMessengerAnalytics.Application.Workflows;
using MultiMessengerAnalytics.Domain;

namespace MultiMessengerAnalytics.Benchmarks.Infrastructure;

/// <summary>Reports what BenchmarkDotNet cannot: what a loaded dialog retains. Run it under Release.</summary>
public static class AssemblyMemoryReport
{
    private static readonly int[] DialogSizes =
        [SyntheticDialogFactory.TypicalDialogSize, SyntheticDialogFactory.LargeDialogSize];

    public static void Run()
    {
        Console.WriteLine($"Assembly memory report — server GC: {System.Runtime.GCSettings.IsServerGC}, "
            + $"{Environment.Version}, {(Environment.Is64BitProcess ? "x64" : "x86")}");

        foreach (var messageCount in DialogSizes)
            Report(messageCount);
    }

    private static void Report(int messageCount)
    {
        var empty = SettledHeapSize();

        var chunks = SyntheticDialogFactory.CreateChunks(messageCount);
        var withChunks = SettledHeapSize();
        var chunkBytes = new ByteSize(withChunks - empty);

        var largeObjectsBefore = LargeObjectHeapSize();
        var gen0Before = GC.CollectionCount(0);
        var gen1Before = GC.CollectionCount(1);
        var gen2Before = GC.CollectionCount(2);
        var allocatedBefore = GC.GetTotalAllocatedBytes(precise: true);

        var messages = MessageAssembly.Assemble(chunks, SyntheticDialogFactory.Zones);

        var allocated = new ByteSize(GC.GetTotalAllocatedBytes(precise: true) - allocatedBefore);
        var gen0 = GC.CollectionCount(0) - gen0Before;
        var gen1 = GC.CollectionCount(1) - gen1Before;
        var gen2 = GC.CollectionCount(2) - gen2Before;

        var withBoth = SettledHeapSize();
        var messageBytes = new ByteSize(withBoth - withChunks);
        var largeObjects = new ByteSize(LargeObjectHeapSize() - largeObjectsBefore);

        Console.WriteLine();
        Console.WriteLine($"--- {messageCount:N0} distinct messages ({chunks.Count:N0} chunks, "
            + $"{chunks.Sum(x => x.Count):N0} raw entries, {messages.Length:N0} assembled) ---");
        Console.WriteLine($"  retained chunks            : {chunkBytes} "
            + $"({chunkBytes.Bytes / (double)messageCount:N0} B/message)");
        Console.WriteLine($"  retained assembled corpus  : {messageBytes} "
            + $"({messageBytes.Bytes / (double)messageCount:N0} B/message)");
        Console.WriteLine($"  chunks as share of both    : {chunkBytes.Bytes * 100.0 / (chunkBytes.Bytes + messageBytes.Bytes):N1} %");
        Console.WriteLine($"  transient allocation       : {allocated} "
            + $"({allocated.Bytes / (double)messageBytes.Bytes:N2}x the corpus it produces)");
        Console.WriteLine($"  collections during merge   : gen0 {gen0}, gen1 {gen1}, gen2 {gen2}");
        Console.WriteLine($"  large object heap growth   : {largeObjects}");

        GC.KeepAlive(chunks);
        GC.KeepAlive(messages);
    }

    // Index 3 is the large object heap; read after a settling collection, so it excludes the merge's garbage.
    private static long LargeObjectHeapSize() => GC.GetGCMemoryInfo().GenerationInfo[3].SizeAfterBytes;

    // The second collection reclaims what the first made finalizable, so the reading is the live set alone.
    private static long SettledHeapSize()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        return GC.GetTotalMemory(forceFullCollection: true);
    }
}
