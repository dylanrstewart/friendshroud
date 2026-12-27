using Kiln;

namespace SoloPenalty;

public sealed class KilnWorldSettings : IWorldSettings
{
    public bool Available => Settings.Available;
    public bool Ready => Settings.Ready;

    public bool Has(string name) => Settings.Available && Settings.Has(name);

    public object Get(string name)
    {
        if (!Settings.Available) throw new InvalidOperationException("kiln.settings is unavailable");
        return Settings.Get(name);
    }

    public bool TrySet(string name, object value, out object? before, out object? after, out string error, bool resend = true, bool anyValue = false)
    {
        if (!Settings.Available)
        {
            before = after = null;
            error = "kiln.settings is unavailable";
            return false;
        }
        var ok = Settings.TrySet(name, value, out var change, out error, resend, anyValue);
        before = change?.Before;
        after = change?.After;
        return ok;
    }
}
