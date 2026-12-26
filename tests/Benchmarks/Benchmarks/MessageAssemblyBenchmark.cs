using BenchmarkDotNet.Attributes;

using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Workflows;
using MultiMessengerAnalytics.Benchmarks.Infrastructure;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Benchmarks.Benchmarks;

/// <summary>The baseline skips dedupe and ordering, so the allocation ratio is the merge's transient cost.</summary>
[MemoryDiagnoser]
public class MessageAssemblyBenchmark
{
    private IReadOnlyList<MessageChunk> _chunks = null!;

    [Params(SyntheticDialogFactory.TypicalDialogSize, SyntheticDialogFactory.LargeDialogSize)]
    public int MessageCount { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _chunks = SyntheticDialogFactory.CreateChunks(MessageCount);
        Console.WriteLine($"{_chunks.Count} chunks, {_chunks.Sum(x => x.Count)} raw messages, {MessageCount} distinct");
    }

    /// <summary>Keeps the ~2% boundary duplicates the merge drops, so it slightly overstates the floor.</summary>
    [Benchmark(Baseline = true, Description = "Project only (output floor)")]
    public Message[] ProjectOnly()
        => _chunks.SelectMany(x => x).Select(x => x.ToDomain(SyntheticDialogFactory.Zones)).ToArray();

    [Benchmark(Description = "Assemble (dedupe + project + order)")]
    public Message[] Assemble()
        => MessageAssembly.Assemble(_chunks, SyntheticDialogFactory.Zones);
}
