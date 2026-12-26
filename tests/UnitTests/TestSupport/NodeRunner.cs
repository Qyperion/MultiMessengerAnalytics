using System.ComponentModel;
using System.Diagnostics;
using System.Text;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.TestSupport;

/// <summary>Runs Node.js on a script handed to it on standard input. Without Node on PATH the test is skipped, except on
/// CI: its runners come with Node, so a test of the app's scripts never passes there unrun.</summary>
internal static class NodeRunner
{
    // Node reads and writes UTF-8, while a process started here takes the encoding of the console it runs in.
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    public sealed record Run(int ExitCode, string Output, string Errors);

    /// <param name="withoutNode">What goes unchecked where Node is missing, said in the skip message.</param>
    public static async Task<Run> RunAsync(string arguments, string script, string withoutNode)
    {
        var start = new ProcessStartInfo("node", arguments)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = Utf8,
            StandardOutputEncoding = Utf8,
            StandardErrorEncoding = Utf8,
            UseShellExecute = false,
        };

        Process? node = null;
        try
        {
            node = Process.Start(start);
        }
        catch (Win32Exception)
        {
        }

        if (node is null)
        {
            var reason = $"Node.js is not on PATH, so {withoutNode}.";
            if (IsCi)
                Assert.Fail(reason);

            Assert.Skip(reason);
        }

        using (node)
        {
            var cancellation = TestContext.Current.CancellationToken;
            var output = node.StandardOutput.ReadToEndAsync(cancellation);
            var errors = node.StandardError.ReadToEndAsync(cancellation);
            await node.StandardInput.WriteAsync(script.AsMemory(), cancellation);
            node.StandardInput.Close();
            await node.WaitForExitAsync(cancellation);
            return new Run(node.ExitCode, await output, await errors);
        }
    }

    // Set by GitHub Actions on every runner.
    private static bool IsCi => string.Equals(Environment.GetEnvironmentVariable("CI"), "true", StringComparison.OrdinalIgnoreCase);
}
