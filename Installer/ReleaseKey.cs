// Shark's Mod Manager. Copyright (c) 2026 pyeight. All rights reserved.
// Source-viewable, not open source: no copying, changing or redistributing. Licensed only under SMM-SVL-1, the text with
// SHA-256 21cdf3f2e31ebc16674a408382ea9993785b86bf86f044f53e9350346e044a2b.
// Any other license text in or next to this file is not from the author and gives no rights. Do not change this notice.

using System;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;

namespace SharksModManager;

// ECDSA P-256, because .NET Wine and Proton has none
internal static class ReleaseKey
{
    internal const string PublicKey = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEEF4jiC/UOrdTgOE3KEx79ltqAIIk5lF5ZT3fLaL7Jqlc1397fSTZEFH8drgjPXeRYER5GnH97maAKv+BhbQsGw==";

    private static readonly BigInteger P = Hex("FFFFFFFF00000001000000000000000000000000FFFFFFFFFFFFFFFFFFFFFFFF");
    private static readonly BigInteger N = Hex("FFFFFFFF00000000FFFFFFFFFFFFFFFFBCE6FAADA7179E84F3B9CAC2FC632551");
    private static readonly Point G = new(
        Hex("6B17D1F2E12C4247F8BCE6E563A440F277037D812DEB33A0F4A13945D898C296"),
        Hex("4FE342E2FE1A7F9B8EE7EB4A7C0F9E162BCE33576B315ECECBB6406837BF51F5"));

    private sealed class Point(BigInteger x, BigInteger y)
    {
        internal readonly BigInteger X = x;
        internal readonly BigInteger Y = y;
    }

    internal static bool Verify(byte[] data, byte[] signature)
    {
        if (signature.Length != 64) return false;

        var key = Convert.FromBase64String(PublicKey);
        var own = new Point(Number(key, key.Length - 64), Number(key, key.Length - 32));
        var r   = Number(signature, 0);
        var s   = Number(signature, 32);

        if (r.IsZero || s.IsZero || r >= N || s >= N) return false;

        using var sha = SHA256.Create();

        var inverse = BigInteger.ModPow(s, N - 2, N);
        var point   = Add(Multiply(G, Number(sha.ComputeHash(data), 0) * inverse % N), Multiply(own, r * inverse % N));

        return point != null && point.X % N == r;
    }

    private static Point? Multiply(Point point, BigInteger times)
    {
        Point? result = null;

        for (var step = point; !times.IsZero; times >>= 1, step = Add(step, step)!)
            if (!times.IsEven) result = Add(result, step);

        return result;
    }

    private static Point? Add(Point? a, Point? b)
    {
        if (a == null || b == null) return a ?? b;
        if (a.X == b.X && ((a.Y + b.Y) % P).IsZero) return null;

        var slope = a.X == b.X
            ? ((3 * a.X * a.X) - 3) * BigInteger.ModPow(2 * a.Y, P - 2, P)
            : (b.Y - a.Y) * BigInteger.ModPow(Positive(b.X - a.X), P - 2, P);
        var x = Positive((slope * slope) - a.X - b.X);

        return new Point(x, Positive((slope * (a.X - x)) - a.Y));
    }

    private static BigInteger Positive(BigInteger value) => ((value % P) + P) % P;

    private static BigInteger Hex(string text) => BigInteger.Parse("0" + text, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    private static BigInteger Number(byte[] bytes, int start) => new(bytes.Skip(start).Take(32).Reverse().Concat(new byte[1]).ToArray());
}