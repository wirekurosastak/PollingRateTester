using Avalonia.Input;

namespace Wireinput.Input;

/// <summary>Finds the number of a key that the window got. Only keys that write something matter: they differ between layouts.</summary>
internal static class PhysicalKeys
{
    private static readonly Dictionary<PhysicalKey, int> Codes = MakeCodes();

    public static int CodeOf(PhysicalKey key) => Codes.GetValueOrDefault(key);

    private static Dictionary<PhysicalKey, int> MakeCodes()
    {
        var codes = new Dictionary<PhysicalKey, int> { [PhysicalKey.Backquote] = 41, [PhysicalKey.Backslash] = Keys.Backslash, [PhysicalKey.IntlBackslash] = Keys.International };
        void Row(int first, params PhysicalKey[] keys)
        {
            foreach (PhysicalKey key in keys) codes[key] = first++;
        }
        Row(2, PhysicalKey.Digit1, PhysicalKey.Digit2, PhysicalKey.Digit3, PhysicalKey.Digit4, PhysicalKey.Digit5, PhysicalKey.Digit6, PhysicalKey.Digit7,
            PhysicalKey.Digit8, PhysicalKey.Digit9, PhysicalKey.Digit0, PhysicalKey.Minus, PhysicalKey.Equal);
        Row(16, PhysicalKey.Q, PhysicalKey.W, PhysicalKey.E, PhysicalKey.R, PhysicalKey.T, PhysicalKey.Y, PhysicalKey.U, PhysicalKey.I, PhysicalKey.O, PhysicalKey.P,
            PhysicalKey.BracketLeft, PhysicalKey.BracketRight);
        Row(30, PhysicalKey.A, PhysicalKey.S, PhysicalKey.D, PhysicalKey.F, PhysicalKey.G, PhysicalKey.H, PhysicalKey.J, PhysicalKey.K, PhysicalKey.L,
            PhysicalKey.Semicolon, PhysicalKey.Quote);
        Row(44, PhysicalKey.Z, PhysicalKey.X, PhysicalKey.C, PhysicalKey.V, PhysicalKey.B, PhysicalKey.N, PhysicalKey.M, PhysicalKey.Comma, PhysicalKey.Period, PhysicalKey.Slash);
        return codes;
    }
}
