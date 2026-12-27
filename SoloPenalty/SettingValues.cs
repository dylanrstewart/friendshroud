namespace SoloPenalty;

public static class SettingValues
{
    public static bool TryDouble(object? value, out double number)
    {
        switch (value)
        {
            case double d:
                number = d;
                return true;
            case float f:
                number = f;
                return true;
            case int i:
                number = i;
                return true;
            case long l:
                number = l;
                return true;
            case decimal m:
                number = (double)m;
                return true;
            case string s when double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var parsed):
                number = parsed;
                return true;
            default:
                number = 0;
                return false;
        }
    }

    public static bool Same(object? current, object? expected)
    {
        if (Equals(current, expected)) return true;
        if (TryDouble(current, out var a) && TryDouble(expected, out var b))
            return Math.Abs(a - b) < 1e-9;
        return false;
    }
}
