using SoloPenalty;

namespace SoloPenalty.Tests;

public sealed class MemoryWorldSettings : IWorldSettings
{
    private readonly Dictionary<string, double> _values = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _missing = new(StringComparer.OrdinalIgnoreCase);

    public bool Available { get; set; } = true;
    public bool Ready { get; set; } = true;
    public int SetCalls { get; private set; }
    public List<(string Name, object Value, bool Resend, bool AnyValue)> Sets { get; } = [];

    public MemoryWorldSettings(params (string Name, double Value)[] values)
    {
        foreach (var (name, value) in values) _values[name] = value;
    }

    public void SetRaw(string name, double value) => _values[name] = value;
    public void Miss(string name) => _missing.Add(name);
    public double this[string name] => _values[name];

    public bool Has(string name) => !_missing.Contains(name) && _values.ContainsKey(name);

    public object Get(string name)
    {
        if (!Has(name)) throw new KeyNotFoundException(name);
        return _values[name];
    }

    public bool TrySet(string name, object value, out object? before, out object? after, out string error, bool resend = true, bool anyValue = false)
    {
        before = after = null;
        error = "";
        if (!Has(name))
        {
            error = "unknown setting";
            return false;
        }
        if (!SettingValues.TryDouble(value, out var next))
        {
            error = "not a number";
            return false;
        }
        before = _values[name];
        _values[name] = next;
        after = next;
        SetCalls++;
        Sets.Add((name, next, resend, anyValue));
        return true;
    }
}
