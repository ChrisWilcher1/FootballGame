// The sine, cosine, tangent and arctangent are the FreeBSD msun (fdlibm) ones, by way of musl, and so are Exp and Log:
// Copyright (C) 1993 by Sun Microsystems, Inc. All rights reserved. Developed at SunPro, a Sun Microsystems, Inc. business.
// Permission to use, copy, modify, and distribute this software is freely granted, provided that this notice is preserved.
using System;

namespace FootballGame.Sim.Core
{
    /// <summary>
    /// The simulation's own Sin, Cos, Tan, Atan2, Exp, Log and Pow(2, y). The system's versions round the last bit
    /// differently from one platform (and possibly one iOS version) to the next, which is enough to send two copies of a
    /// game apart. These use only + - * / and floor, which IEEE 754 fixes to the bit, so every device gets the same number.
    /// </summary>
    public static class DetMath
    {
        static uint Hi(double x) => (uint)(BitConverter.DoubleToInt64Bits(x) >> 32);
        static double CutLow(double x) => BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(x) & unchecked((long)0xFFFFFFFF00000000UL));

        // ---- sine, cosine, tangent
        const double InvPio2 = 6.36619772367581382433e-01, P1 = 1.57079632673412561417e+00, P1t = 6.07710050650619224932e-11,
            P2 = 6.07710050630396597660e-11, P2t = 2.02226624879595063154e-21, P3 = 2.02226624871116645580e-21, P3t = 8.47842766036889956997e-32;
        const double Pio4 = 7.85398163397448278999e-01, Pio4Lo = 3.06161699786838301793e-17;

        static double KSin(double x, double y)
        {
            double z = x * x, w = z * z;
            double r = 8.33333333332248946124e-03 + z * (-1.98412698298579493134e-04 + z * 2.75573137070700676789e-06) + z * w * (-2.50507602534068634195e-08 + z * 1.58969099521155010221e-10);
            double v = z * x;
            return x - ((z * (0.5 * y - v * r) - y) - v * -1.66666666666666324348e-01);
        }

        static double KCos(double x, double y)
        {
            double z = x * x, w = z * z;
            double r = z * (4.16666666666666019037e-02 + z * (-1.38888888888741095749e-03 + z * 2.48015872894767294178e-05)) + w * w * (-2.75573143513906633035e-07 + z * (2.08757232129817482790e-09 + z * -1.13596475577881948265e-11));
            double hz = 0.5 * z; w = 1.0 - hz;
            return w + (((1.0 - w) - hz) + (z * r - x * y));
        }

        static double KTan(double x, double y, bool odd)
        {
            bool big = (Hi(x) & 0x7fffffff) >= 0x3FE59428, neg = false;
            if (big) { neg = x < 0; if (neg) { x = -x; y = -y; } x = (Pio4 - x) + (Pio4Lo - y); y = 0; }
            double z = x * x, w = z * z;
            double r = 1.33333333333201242699e-01 + w * (2.18694882948595424599e-02 + w * (3.59207910759131235356e-03 + w * (5.88041240820264096874e-04 + w * (7.81794442939557092300e-05 + w * -1.85586374855275456654e-05))));
            double v = z * (5.39682539762260521377e-02 + w * (8.86323982359930005737e-03 + w * (1.45620945432529025516e-03 + w * (2.46463134818469906812e-04 + w * (7.14072491382608190305e-05 + w * 2.59073051863633712884e-05)))));
            double s = z * x;
            r = y + z * (s * (r + v) + y) + s * 3.33333333333334091986e-01;
            w = x + r;
            if (big) { s = odd ? -1 : 1; v = s - 2.0 * (x + (r - w * w / (w + s))); return neg ? -v : v; }
            if (!odd) return w;
            double w0 = CutLow(w), a = -1.0 / w, a0 = CutLow(a);
            v = r - (w0 - x);
            return a0 + a * (1.0 + a0 * w0 + a0 * v);
        }

        /// <summary>x less the nearest multiple of pi/2, as y0 + y1; returns which multiple.</summary>
        static int Reduce(double x, out double y0, out double y1)
        {
            if (Math.Abs(x) > 1e6) x %= 2 * Math.PI;   // no angle in the game gets near this; % is exact, so still the same everywhere
            double fn = Math.Floor(x * InvPio2 + 0.5), r = x - fn * P1, w = fn * P1t;
            y0 = r - w;
            int ex = (int)(Hi(x) >> 20 & 0x7ff);
            if (ex - (int)(Hi(y0) >> 20 & 0x7ff) > 16)
            {
                double t = r; w = fn * P2; r = t - w; w = fn * P2t - ((t - r) - w); y0 = r - w;
                if (ex - (int)(Hi(y0) >> 20 & 0x7ff) > 49) { t = r; w = fn * P3; r = t - w; w = fn * P3t - ((t - r) - w); y0 = r - w; }
            }
            y1 = (r - y0) - w;
            return (int)fn;
        }

        public static double Sin(double x)
        {
            if (Math.Abs(x) <= Pio4) return KSin(x, 0);
            int n = Reduce(x, out double a, out double b) & 3;
            return n == 0 ? KSin(a, b) : n == 1 ? KCos(a, b) : n == 2 ? -KSin(a, b) : -KCos(a, b);
        }

        public static double Cos(double x)
        {
            if (Math.Abs(x) <= Pio4) return KCos(x, 0);
            int n = Reduce(x, out double a, out double b) & 3;
            return n == 0 ? KCos(a, b) : n == 1 ? -KSin(a, b) : n == 2 ? -KCos(a, b) : KSin(a, b);
        }

        public static double Tan(double x)
        {
            if (Math.Abs(x) <= Pio4) return KTan(x, 0, false);
            int n = Reduce(x, out double a, out double b);
            return KTan(a, b, (n & 1) != 0);
        }

        // ---- arctangent
        public static double Atan(double x)
        {
            double ax = Math.Abs(x), hi = 0, lo = 0; bool small = ax < 0.4375, neg = x < 0;
            if (ax < 7.450580596923828e-09) return x;
            if (!small)
            {
                if (ax > 7.378697629483821e19) return neg ? -Math.PI / 2 : Math.PI / 2;
                if (ax < 0.6875) { hi = 4.63647609000806093515e-01; lo = 2.26987774529616870924e-17; x = (2.0 * ax - 1.0) / (2.0 + ax); }
                else if (ax < 1.1875) { hi = 7.85398163397448278999e-01; lo = 3.06161699786838301793e-17; x = (ax - 1.0) / (ax + 1.0); }
                else if (ax < 2.4375) { hi = 9.82793723247329054082e-01; lo = 1.39033110312309984516e-17; x = (ax - 1.5) / (1.0 + 1.5 * ax); }
                else { hi = 1.57079632679489655800e+00; lo = 6.12323399573676603587e-17; x = -1.0 / ax; }
            }
            double z = x * x, w = z * z;
            double s1 = z * (3.33333333333329318027e-01 + w * (1.42857142725034663711e-01 + w * (9.09088713343650656196e-02 + w * (6.66107313738753120669e-02 + w * (4.97687799461593236017e-02 + w * 1.62858201153657823623e-02)))));
            double s2 = w * (-1.99999999998764832476e-01 + w * (-1.11111104054623557880e-01 + w * (-7.69187620504482999495e-02 + w * (-5.83357013379057348645e-02 + w * -3.65315727442169155270e-02))));
            if (small) return x - x * (s1 + s2);
            z = hi - (x * (s1 + s2) - lo - x);
            return neg ? -z : z;
        }

        public static double Atan2(double y, double x)
        {
            if (double.IsNaN(x) || double.IsNaN(y)) return double.NaN;
            bool ny = BitConverter.DoubleToInt64Bits(y) < 0, nx = BitConverter.DoubleToInt64Bits(x) < 0;
            if (y == 0) return nx ? (ny ? -Math.PI : Math.PI) : y;
            if (x == 0) return ny ? -Math.PI / 2 : Math.PI / 2;
            double z = Atan(Math.Abs(y / x));   // infinities never reach the simulation
            if (nx) { z = Math.PI - (z - 1.2246467991473531772E-16); }
            return ny ? -z : z;
        }

        // ---- exponential and logarithm
        const double Ln2Hi = 6.93147180369123816490e-01, Ln2Lo = 1.90821492927058770002e-10, InvLn2 = 1.44269504088896338700e+00;

        static double Scale(double v, int k) => k >= -1022 && k <= 1023
            ? v * BitConverter.Int64BitsToDouble((long)(k + 1023) << 52)
            : k > 0 ? v * BitConverter.Int64BitsToDouble(0x7FE0000000000000L) * 2 : v * BitConverter.Int64BitsToDouble((long)(k + 1023 + 200) << 52) * 6.223015277861142e-61;

        static double ExpOf(double hi, double lo, int k)
        {
            double r = hi - lo, t = r * r;
            double c = r - t * (1.66666666666666019037e-01 + t * (-2.77777777770155933842e-03 + t * (6.61375632143793436117e-05 + t * (-1.65339022054652515390e-06 + t * 4.13813679705723846039e-08))));
            return Scale(1.0 - ((lo - (r * c) / (2.0 - c)) - hi), k);
        }

        public static double Exp(double x)
        {
            if (double.IsNaN(x)) return x;
            if (x > 709.782712893384) return double.PositiveInfinity;
            if (x < -745.1332191019411) return 0;
            double k = Math.Floor(x * InvLn2 + 0.5);
            return ExpOf(x - k * Ln2Hi, k * Ln2Lo, (int)k);
        }

        /// <summary>2 to the power y (the only base the game uses).</summary>
        public static double Exp2(double y)
        {
            if (double.IsNaN(y)) return y;
            if (y >= 1024) return double.PositiveInfinity;
            if (y < -1075) return 0;
            double k = Math.Floor(y + 0.5), f = y - k;   // f is exact
            return ExpOf(f * Ln2Hi, -(f * Ln2Lo), (int)k);
        }

        public static double Log(double x)
        {
            if (x == 0) return double.NegativeInfinity;
            if (!(x > 0)) return double.NaN;
            if (double.IsPositiveInfinity(x)) return x;
            int k = 0;
            if (x < 2.2250738585072014E-308) { k = -54; x *= 18014398509481984.0; }
            long b = BitConverter.DoubleToInt64Bits(x);
            uint h = (uint)(b >> 32) + (0x3ff00000 - 0x3fe6a09e);
            k += (int)(h >> 20) - 0x3ff;
            h = (h & 0x000fffff) + 0x3fe6a09e;
            double f = BitConverter.Int64BitsToDouble((long)h << 32 | (b & 0xffffffffL)) - 1.0;
            double hfsq = 0.5 * f * f, s = f / (2.0 + f), z = s * s, w = z * z;
            double t1 = w * (3.999999999940941908e-01 + w * (2.222219843214978396e-01 + w * 1.531383769920937332e-01));
            double t2 = z * (6.666666666666735130e-01 + w * (2.857142874366239149e-01 + w * (1.818357216161805012e-01 + w * 1.479819860511658591e-01)));
            return s * (hfsq + (t2 + t1)) + k * Ln2Lo - hfsq + f + k * Ln2Hi;
        }

        public static double Log2(double x) => Log(x) * InvLn2;
    }
}
