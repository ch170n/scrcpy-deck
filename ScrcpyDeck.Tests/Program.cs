namespace ScrcpyDeck.Tests;

internal static class Program
{
    [STAThread]
    private static int Main()
    {
        Console.WriteLine("Running ScrcpyDeck Automated Verification Suite...");
        Console.WriteLine();

        var runner = new TestRunner();
        ValidationAndConfigTests.Register(runner);
        ScrcpyCommandAndValidationTests.Register(runner);
        ServiceAndArchiveTests.Register(runner);
        UiResourceAndLocalizationTests.Register(runner);

        return runner.Summarize();
    }
}
