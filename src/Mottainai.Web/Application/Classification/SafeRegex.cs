using System.Text.RegularExpressions;

namespace Mottainai.Web.Application.Classification;

/// <summary>
/// Regular expressions in rules are written by people (and, through the MCP, by a model) and run over every movement, so they run in linear time: <c>NonBacktracking</c> has no
/// catastrophic backtracking, and it refuses lookarounds, backreferences and atomic groups, which the rule language does not need. A timeout is the second fence.
/// </summary>
public static class SafeRegex
{
    public const int MaxPatternLength = 200;

    // NonBacktracking builds its state machine lazily, so the first match of a cold pattern is the slow one: under load (a busy replica, a CI runner running two test projects
    // at once) it took more than 50 ms and a rule silently stopped matching. The engine is linear-time anyway, so the timeout is only the second fence.
    public static readonly TimeSpan Timeout = TimeSpan.FromMilliseconds(250);

    /// <summary>Compiles the pattern (accents and case are ignored, as for every text condition) or says why it cannot be used.</summary>
    public static bool TryCreate(string pattern, out Regex? regex, out string? errorCode)
    {
        regex = null;
        errorCode = null;
        if (pattern.Length is 0 or > MaxPatternLength)
        {
            errorCode = pattern.Length == 0 ? "value-required" : "regex-too-long";
            return false;
        }

        try
        {
            regex = new Regex(TextNormalizer.StripAccents(pattern), RegexOptions.NonBacktracking | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, Timeout);
            return true;
        }
        catch (NotSupportedException)
        {
            errorCode = "regex-unsupported";
            return false;
        }
        catch (ArgumentException)
        {
            errorCode = "regex-invalid";
            return false;
        }
    }

    /// <summary>A match that runs out of time counts as "does not match": one bad pattern never stops a whole classification.</summary>
    public static bool IsMatch(Regex regex, string text)
    {
        try
        {
            return regex.IsMatch(text);
        }
        catch (RegexMatchTimeoutException)
        {
            return false;
        }
    }
}
