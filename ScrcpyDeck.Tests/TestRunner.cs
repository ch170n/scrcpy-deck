namespace ScrcpyDeck.Tests;

internal sealed class TestRunner
{
    private int _passed;
    private int _failed;

    public void Run(string name, Action testAction)
    {
        try
        {
            testAction();
            _passed++;
            Console.WriteLine($"  [PASS] {name}");
        }
        catch (Exception ex)
        {
            _failed++;
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"  [FAIL] {name}: {ex.Message}");
            Console.ResetColor();
        }
    }

    public int Summarize()
    {
        Console.WriteLine();
        Console.WriteLine($"Test Summary: {_passed} passed, {_failed} failed.");
        return _failed == 0 ? 0 : 1;
    }

    public static void AssertTrue(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    public static void AssertFalse(bool condition, string message)
    {
        if (condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    public static void AssertEqual<T>(T expected, T actual, string message)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new InvalidOperationException($"{message} (expected '{expected}', actual '{actual}')");
        }
    }

    public static void AssertContains(string haystack, string needle, string message)
    {
        if (!haystack.Contains(needle, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"{message} (expected substring '{needle}' in '{haystack}')");
        }
    }

    public static void AssertThrows<TException>(Action action, string message) where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException)
        {
            return;
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"{message} (expected {typeof(TException).Name}, got {ex.GetType().Name}: {ex.Message})");
        }

        throw new InvalidOperationException($"{message} (expected {typeof(TException).Name}, but no exception was thrown)");
    }
}
