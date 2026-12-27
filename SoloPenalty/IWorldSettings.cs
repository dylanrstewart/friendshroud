namespace SoloPenalty;

/// <summary>Live world settings. The Kiln adapter talks to <c>Kiln.Settings</c>; tests use an in-memory fake.</summary>
public interface IWorldSettings
{
    bool Available { get; }
    bool Ready { get; }
    bool Has(string name);
    object Get(string name);
    bool TrySet(string name, object value, out object? before, out object? after, out string error, bool resend = true, bool anyValue = false);
}
