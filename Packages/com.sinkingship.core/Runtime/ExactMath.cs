using System;

namespace SinkingShip.Core
{
    /// <summary>
    /// The sim's own sine, cosine, tangent, arc functions and power: the same bits on every
    /// platform and runtime, since nothing here asks the platform's C library. Each is worked
    /// in 64-bit arithmetic from additions, multiplications, divisions, a square root and a
    /// floor (which IEEE 754 rounds one way) and from a number's own bits; no expression
    /// here is a * b + c that a fused multiply-add would change without a compiler's leave
    /// (docs/porting.md, One answer on every machine). A NaN answered is always the one NaN.
    ///
    /// The algorithms and their constants are FreeBSD msun's, which are fdlibm's
    /// (https://github.com/freebsd/freebsd-src/tree/main/lib/msun/src: k_sin.c, k_cos.c,
    /// k_tan.c, e_rem_pio2.c, k_rem_pio2.c, s_sin.c, s_cos.c, s_tan.c, s_atan.c, e_atan2.c,
    /// e_asin.c, e_pow.c), each within one unit in the last place of the true value, with
    /// one correction to the power's constants, told where they stand. Their notice:
    ///
    ///   Copyright (C) 1993 by Sun Microsystems, Inc. All rights reserved.
    ///
    ///   Developed at SunSoft, a Sun Microsystems, Inc. business.
    ///   Permission to use, copy, modify, and distribute this
    ///   software is freely granted, provided that this notice
    ///   is preserved.
    ///
    /// and k_tan.c's: Copyright 2004 Sun Microsystems, Inc. All Rights Reserved. Permission
    /// to use, copy, modify, and distribute this software is freely granted, provided that
    /// this notice is preserved.
    ///
    /// A constant's comment is its bits; sim/Core.Tests/ExactMathTests holds a table of
    /// answers to the bit, and the platform's own library within a unit in the last place.
    /// </summary>
    public static class ExactMath
    {
        private const double Two24 = 16777216.0;
        private const double TwoM24 = 5.9604644775390625e-08;
        private const double Two53 = 9007199254740992.0;

        // Scalbn's steps: 2^1023, and 2^-1022 × 2^53.
        private static readonly double TwoTo1023 = BitConverter.Int64BitsToDouble(0x7FE0000000000000L);
        private static readonly double TwoToMinus969 = BitConverter.Int64BitsToDouble(0x0360000000000000L);

        // The one NaN: the quiet one a division of nothing by nothing gives on x86-64.
        private static readonly double NaN = BitConverter.Int64BitsToDouble(unchecked((long)0xFFF8000000000000UL));

        // k_sin.c
        private const double S1 = -1.66666666666666324348e-01; // 0xBFC5555555555549
        private const double S2 = 8.33333333332248946124e-03; // 0x3F8111111110F8A6
        private const double S3 = -1.98412698298579493134e-04; // 0xBF2A01A019C161D5
        private const double S4 = 2.75573137070700676789e-06; // 0x3EC71DE357B1FE7D
        private const double S5 = -2.50507602534068634195e-08; // 0xBE5AE5E68A2B9CEB
        private const double S6 = 1.58969099521155010221e-10; // 0x3DE5D93A5ACFD57C

        // k_cos.c
        private const double C1 = 4.16666666666666019037e-02; // 0x3FA555555555554C
        private const double C2 = -1.38888888888741095749e-03; // 0xBF56C16C16C15177
        private const double C3 = 2.48015872894767294178e-05; // 0x3EFA01A019CB1590
        private const double C4 = -2.75573143513906633035e-07; // 0xBE927E4F809C52AD
        private const double C5 = 2.08757232129817482790e-09; // 0x3E21EE9EBDB4B1C4
        private const double C6 = -1.13596475577881948265e-11; // 0xBDA8FAE9BE8838D4

        // k_tan.c
        private const double T0 = 3.33333333333334091986e-01; // 0x3FD5555555555563
        private const double T1 = 1.33333333333201242699e-01; // 0x3FC111111110FE7A
        private const double T2 = 5.39682539762260521377e-02; // 0x3FABA1BA1BB341FE
        private const double T3 = 2.18694882948595424599e-02; // 0x3F9664F48406D637
        private const double T4 = 8.86323982359930005737e-03; // 0x3F8226E3E96E8493
        private const double T5 = 3.59207910759131235356e-03; // 0x3F6D6D22C9560328
        private const double T6 = 1.45620945432529025516e-03; // 0x3F57DBC8FEE08315
        private const double T7 = 5.88041240820264096874e-04; // 0x3F4344D8F2F26501
        private const double T8 = 2.46463134818469906812e-04; // 0x3F3026F71A8D1068
        private const double T9 = 7.81794442939557092300e-05; // 0x3F147E88A03792A6
        private const double T10 = 7.14072491382608190305e-05; // 0x3F12B80F32F0A7E9
        private const double T11 = -1.85586374855275456654e-05; // 0xBEF375CBDB605373
        private const double T12 = 2.59073051863633712884e-05; // 0x3EFB2A7074BF7AD4
        private const double PiOver4 = 7.85398163397448278999e-01; // 0x3FE921FB54442D18
        private const double PiOver4Low = 3.06161699786838301793e-17; // 0x3C81A62633145C07

        // e_rem_pio2.c
        private const double InvPiOver2 = 6.36619772367581382433e-01; // 0x3FE45F306DC9C883
        private const double PiOver2A = 1.57079632673412561417e+00; // 0x3FF921FB54400000
        private const double PiOver2ATail = 6.07710050650619224932e-11; // 0x3DD0B4611A626331
        private const double PiOver2B = 6.07710050630396597660e-11; // 0x3DD0B4611A600000
        private const double PiOver2BTail = 2.02226624879595063154e-21; // 0x3BA3198A2E037073
        private const double PiOver2C = 2.02226624871116645580e-21; // 0x3BA3198A2E000000
        private const double PiOver2CTail = 8.47842766036889956997e-32; // 0x397B839A252049C1

        // 1.5 × 2^52: adding and taking it away rounds to the nearest whole number, a half to the even one.
        private const double Rounder = 6755399441055744.0;

        // s_atan.c
        private const double AtanHalfHigh = 4.63647609000806093515e-01; // 0x3FDDAC670561BB4F
        private const double AtanOneHigh = 7.85398163397448278999e-01; // 0x3FE921FB54442D18
        private const double AtanThreeHalvesHigh = 9.82793723247329054082e-01; // 0x3FEF730BD281F69B
        private const double AtanInfHigh = 1.57079632679489655800e+00; // 0x3FF921FB54442D18
        private const double AtanHalfLow = 2.26987774529616870924e-17; // 0x3C7A2B7F222F65E2
        private const double AtanOneLow = 3.06161699786838301793e-17; // 0x3C81A62633145C07
        private const double AtanThreeHalvesLow = 1.39033110312309984516e-17; // 0x3C7007887AF0CBBD
        private const double AtanInfLow = 6.12323399573676603587e-17; // 0x3C91A62633145C07
        private const double A0 = 3.33333333333329318027e-01; // 0x3FD555555555550D
        private const double A1 = -1.99999999998764832476e-01; // 0xBFC999999998EBC4
        private const double A2 = 1.42857142725034663711e-01; // 0x3FC24924920083FF
        private const double A3 = -1.11111104054623557880e-01; // 0xBFBC71C6FE231671
        private const double A4 = 9.09088713343650656196e-02; // 0x3FB745CDC54C206E
        private const double A5 = -7.69187620504482999495e-02; // 0xBFB3B0F2AF749A6D
        private const double A6 = 6.66107313738753120669e-02; // 0x3FB10D66A0D03D51
        private const double A7 = -5.83357013379057348645e-02; // 0xBFADDE2D52DEFD9A
        private const double A8 = 4.97687799461593236017e-02; // 0x3FA97B4B24760DEB
        private const double A9 = -3.65315727442169155270e-02; // 0xBFA2B4442C6A6C2F
        private const double A10 = 1.62858201153657823623e-02; // 0x3F90AD3AE322DA11

        // e_atan2.c
        private const double PiHigh = 3.1415926535897931160e+00; // 0x400921FB54442D18
        private const double PiLow = 1.2246467991473531772e-16; // 0x3CA1A62633145C07

        // e_asin.c
        private const double PiOver2High = 1.57079632679489655800e+00; // 0x3FF921FB54442D18
        private const double PiOver2Low = 6.12323399573676603587e-17; // 0x3C91A62633145C07
        private const double PS0 = 1.66666666666666657415e-01; // 0x3FC5555555555555
        private const double PS1 = -3.25565818622400915405e-01; // 0xBFD4D61203EB6F7D
        private const double PS2 = 2.01212532134862925881e-01; // 0x3FC9C1550E884455
        private const double PS3 = -4.00555345006794114027e-02; // 0xBFA48228B5688F3B
        private const double PS4 = 7.91534994289814532176e-04; // 0x3F49EFE07501B288
        private const double PS5 = 3.47933107596021167570e-05; // 0x3F023DE10DFDF709
        private const double QS1 = -2.40339491173441421878e+00; // 0xC0033A271C8A2D4B
        private const double QS2 = 2.02094576023350569471e+00; // 0x40002AE59C598AC8
        private const double QS3 = -6.88283971605453293030e-01; // 0xBFE6066C1B8D0159
        private const double QS4 = 7.70381505559019352791e-02; // 0x3FB3B8C5B12E9282

        // e_pow.c
        private const double DpHigh = 5.84962487220764160156e-01; // 0x3FE2B80340000000
        private const double DpLow = 1.35003920212974897128e-08; // 0x3E4CFDEB43CFD006
        private const double L1 = 5.99999999999994648725e-01; // 0x3FE3333333333303
        private const double L2 = 4.28571428578550184252e-01; // 0x3FDB6DB6DB6FABFF
        private const double L3 = 3.33333329818377432918e-01; // 0x3FD55555518F264D
        private const double L4 = 2.72728123808534006489e-01; // 0x3FD17460A91D4101
        private const double L5 = 2.30660745775561754067e-01; // 0x3FCD864A93C9DB65
        private const double L6 = 2.06975017800338417784e-01; // 0x3FCA7E284A454EEF
        private const double P1 = 1.66666666666666019037e-01; // 0x3FC555555555553E
        private const double P2 = -2.77777777770155933842e-03; // 0xBF66C16C16BEBD93
        private const double P3 = 6.61375632143793436117e-05; // 0x3F11566AAF25DE2C
        private const double P4 = -1.65339022054652515390e-06; // 0xBEBBBD41C5D26BF1
        private const double P5 = 4.13813679705723846039e-08; // 0x3E66376972BEA4D0
        private const double Lg2 = 6.93147180559945286227e-01; // 0x3FE62E42FEFA39EF
        private const double Lg2High = 6.93147182464599609375e-01; // 0x3FE62E4300000000
        private const double Lg2Low = -1.90465429995776804525e-09; // 0xBE205C610CA86C39
        private const double Ovt = 8.0085662595372944372e-17; // 0x3C971547652B82FE
        private const double Cp = 9.61796693925975554329e-01; // 0x3FEEC709DC3A03FD
        private const double CpHigh = 9.61796700954437255859e-01; // 0x3FEEC709E0000000
        private const double CpLow = -7.02846165095275826516e-09; // 0xBE3E2FE0145B01F5
        private const double InvLn2 = 1.44269504088896338700e+00; // 0x3FF71547652B82FE

        // 1/ln 2 in two parts, the first of twenty-one bits. fdlibm's own first part
        // (0x3FF7154760000000) has twenty-four, three more than its comment says and than
        // the product below has room for: there its power is a hundred units in the last
        // place out, for a number within 2^-20 of one to a power past 2^31. These two are
        // not fdlibm's; the second is 1/ln 2 less the first, rounded.
        private const double InvLn2High = 1.44269466400146484375e+00; // 0x3FF7154700000000
        private const double InvLn2Low = 3.76887498563609911454e-07; // 0x3E994AE0BF85DDF4

        // k_rem_pio2.c: 2/π, twenty-four bits a number, the first after the point.
        private static readonly int[] TwoOverPi =
        {
            0xA2F983, 0x6E4E44, 0x1529FC, 0x2757D1, 0xF534DD, 0xC0DB62,
            0x95993C, 0x439041, 0xFE5163, 0xABDEBB, 0xC561B7, 0x246E3A,
            0x424DD2, 0xE00649, 0x2EEA09, 0xD1921C, 0xFE1DEB, 0x1CB129,
            0xA73EE8, 0x8235F5, 0x2EBB44, 0x84E99C, 0x7026B4, 0x5F7E41,
            0x3991D6, 0x398353, 0x39F49C, 0x845F8B, 0xBDF928, 0x3B1FF8,
            0x97FFDE, 0x05980F, 0xEF2F11, 0x8B5A0A, 0x6D1F6D, 0x367ECF,
            0x27CB09, 0xB74F46, 0x3F669E, 0x5FEA2D, 0x7527BA, 0xC7EBE5,
            0xF17B3D, 0x0739F7, 0x8A5292, 0xEA6BFB, 0x5FB11F, 0x8D5D08,
            0x560330, 0x46FC7B, 0x6BABF0, 0xCFBC20, 0x9AF436, 0x1DA9E3,
            0x91615E, 0xE61B08, 0x659985, 0x5F14A0, 0x68408D, 0xFFD880,
            0x4D7327, 0x310606, 0x1556CA, 0x73A8C9, 0x60E27B, 0xC08C6B,
        };

        // k_rem_pio2.c: π/2, twenty-four bits a number.
        private static readonly double[] PiOver2Parts =
        {
            1.57079625129699707031e+00, // 0x3FF921FB40000000
            7.54978941586159635335e-08, // 0x3E74442D00000000
            5.39030252995776476554e-15, // 0x3CF8469880000000
            3.28200341580791294123e-22, // 0x3B78CC5160000000
            1.27065575308067607349e-29, // 0x39F01B8380000000
            1.22933308981111328932e-36, // 0x387A252040000000
            2.73370053816464559624e-44, // 0x36E3822280000000
            2.16741683877804819444e-51, // 0x3569F31D00000000
        };

        public static double Sin(double x)
        {
            int ix = High(x) & 0x7fffffff;
            if (ix <= 0x3fe921fb)
            {
                // Under 2^-26 the sine is the angle, a zero's sign kept.
                return ix < 0x3e500000 ? x : KernelSin(x, 0.0, false);
            }

            if (ix >= 0x7ff00000)
            {
                return NaN;
            }

            int n = RemPiOver2(x, out double y0, out double y1);
            switch (n & 3)
            {
                case 0:
                    return KernelSin(y0, y1, true);
                case 1:
                    return KernelCos(y0, y1);
                case 2:
                    return -KernelSin(y0, y1, true);
                default:
                    return -KernelCos(y0, y1);
            }
        }

        public static double Cos(double x)
        {
            int ix = High(x) & 0x7fffffff;
            if (ix <= 0x3fe921fb)
            {
                return KernelCos(x, 0.0);
            }

            if (ix >= 0x7ff00000)
            {
                return NaN;
            }

            int n = RemPiOver2(x, out double y0, out double y1);
            switch (n & 3)
            {
                case 0:
                    return KernelCos(y0, y1);
                case 1:
                    return -KernelSin(y0, y1, true);
                case 2:
                    return -KernelCos(y0, y1);
                default:
                    return KernelSin(y0, y1, true);
            }
        }

        public static double Tan(double x)
        {
            int ix = High(x) & 0x7fffffff;
            if (ix <= 0x3fe921fb)
            {
                return ix < 0x3e400000 ? x : KernelTan(x, 0.0, 1);
            }

            if (ix >= 0x7ff00000)
            {
                return NaN;
            }

            int n = RemPiOver2(x, out double y0, out double y1);
            return KernelTan(y0, y1, 1 - ((n & 1) << 1));
        }

        public static double Atan(double x)
        {
            int hx = High(x);
            int ix = hx & 0x7fffffff;
            if (ix >= 0x44100000)
            {
                // 2^66 and over.
                if (ix > 0x7ff00000 || (ix == 0x7ff00000 && Low(x) != 0))
                {
                    return NaN;
                }

                return hx > 0 ? AtanInfHigh + AtanInfLow : -AtanInfHigh - AtanInfLow;
            }

            int id;
            if (ix < 0x3fdc0000)
            {
                // Under 7/16; under 2^-29 the arc is the number.
                if (ix < 0x3e200000)
                {
                    return x;
                }

                id = -1;
            }
            else
            {
                x = Fabs(x);
                if (ix < 0x3ff30000)
                {
                    if (ix < 0x3fe60000)
                    {
                        id = 0;
                        x = ((2.0 * x) - 1.0) / (2.0 + x);
                    }
                    else
                    {
                        id = 1;
                        x = (x - 1.0) / (x + 1.0);
                    }
                }
                else if (ix < 0x40038000)
                {
                    id = 2;
                    x = (x - 1.5) / (1.0 + (1.5 * x));
                }
                else
                {
                    id = 3;
                    x = -1.0 / x;
                }
            }

            double z = x * x;
            double w = z * z;
            double s1 = z * (A0 + (w * (A2 + (w * (A4 + (w * (A6 + (w * (A8 + (w * A10))))))))));
            double s2 = w * (A1 + (w * (A3 + (w * (A5 + (w * (A7 + (w * A9))))))));
            if (id < 0)
            {
                return x - (x * (s1 + s2));
            }

            double high;
            double low;
            switch (id)
            {
                case 0:
                    high = AtanHalfHigh;
                    low = AtanHalfLow;
                    break;
                case 1:
                    high = AtanOneHigh;
                    low = AtanOneLow;
                    break;
                case 2:
                    high = AtanThreeHalvesHigh;
                    low = AtanThreeHalvesLow;
                    break;
                default:
                    high = AtanInfHigh;
                    low = AtanInfLow;
                    break;
            }

            z = high - (((x * (s1 + s2)) - low) - x);
            return hx < 0 ? -z : z;
        }

        public static double Atan2(double y, double x)
        {
            if (double.IsNaN(x) || double.IsNaN(y))
            {
                return NaN;
            }

            int hx = High(x);
            int ix = hx & 0x7fffffff;
            uint lx = Low(x);
            int hy = High(y);
            int iy = hy & 0x7fffffff;
            uint ly = Low(y);
            if (hx == 0x3ff00000 && lx == 0)
            {
                return Atan(y);
            }

            // Twice x's sign and y's.
            int m = ((hy >> 31) & 1) | ((hx >> 30) & 2);
            if (iy == 0 && ly == 0)
            {
                switch (m)
                {
                    case 0:
                    case 1:
                        return y;
                    case 2:
                        return PiHigh;
                    default:
                        return -PiHigh;
                }
            }

            if (ix == 0 && lx == 0)
            {
                return hy < 0 ? -PiOver2High : PiOver2High;
            }

            if (ix == 0x7ff00000)
            {
                if (iy == 0x7ff00000)
                {
                    switch (m)
                    {
                        case 0:
                            return PiOver4;
                        case 1:
                            return -PiOver4;
                        case 2:
                            return 3.0 * PiOver4;
                        default:
                            return -3.0 * PiOver4;
                    }
                }

                switch (m)
                {
                    case 0:
                        return 0.0;
                    case 1:
                        return -0.0;
                    case 2:
                        return PiHigh;
                    default:
                        return -PiHigh;
                }
            }

            if (iy == 0x7ff00000)
            {
                return hy < 0 ? -PiOver2High : PiOver2High;
            }

            int k = (iy - ix) >> 20;
            double z;
            if (k > 60)
            {
                // |y/x| over 2^60.
                z = PiOver2High + (0.5 * PiLow);
                m &= 1;
            }
            else if (hx < 0 && k < -60)
            {
                z = 0.0;
            }
            else
            {
                z = Atan(Fabs(y / x));
            }

            switch (m)
            {
                case 0:
                    return z;
                case 1:
                    return -z;
                case 2:
                    return PiHigh - (z - PiLow);
                default:
                    return (z - PiLow) - PiHigh;
            }
        }

        /// <summary>The arc sine; of a number past one either way, NaN.</summary>
        public static double Asin(double x)
        {
            int hx = High(x);
            int ix = hx & 0x7fffffff;
            if (ix >= 0x3ff00000)
            {
                if (ix == 0x3ff00000 && Low(x) == 0)
                {
                    return (x * PiOver2High) + (x * PiOver2Low);
                }

                return NaN;
            }

            double t;
            double p;
            double q;
            double w;
            if (ix < 0x3fe00000)
            {
                // Under a half; under 2^-27 the arc is the number.
                if (ix < 0x3e400000)
                {
                    return x;
                }

                t = x * x;
                p = t * (PS0 + (t * (PS1 + (t * (PS2 + (t * (PS3 + (t * (PS4 + (t * PS5))))))))));
                q = 1.0 + (t * (QS1 + (t * (QS2 + (t * (QS3 + (t * QS4)))))));
                w = p / q;
                return x + (x * w);
            }

            w = 1.0 - Fabs(x);
            t = w * 0.5;
            p = t * (PS0 + (t * (PS1 + (t * (PS2 + (t * (PS3 + (t * (PS4 + (t * PS5))))))))));
            q = 1.0 + (t * (QS1 + (t * (QS2 + (t * (QS3 + (t * QS4)))))));
            double s = SimMath.Sqrt(t);
            if (ix >= 0x3FEF3333)
            {
                // Over 0.975.
                w = p / q;
                t = PiOver2High - ((2.0 * (s + (s * w))) - PiOver2Low);
            }
            else
            {
                w = ClearLow(s);
                double c = (t - (w * w)) / (s + w);
                double r = p / q;
                p = (2.0 * s * r) - (PiOver2Low - (2.0 * c));
                q = PiOver4 - (2.0 * w);
                t = PiOver4 - (p - q);
            }

            return hx > 0 ? t : -t;
        }

        /// <summary>
        /// A number to a power, as C99's pow has every case: anything to the power nothing
        /// is one, one to any power is one, a negative number to a power not whole is NaN.
        /// </summary>
        public static double Pow(double x, double y)
        {
            int hx = High(x);
            uint lx = Low(x);
            int hy = High(y);
            uint ly = Low(y);
            int ix = hx & 0x7fffffff;
            int iy = hy & 0x7fffffff;
            if (iy == 0 && ly == 0)
            {
                return 1.0;
            }

            if (hx == 0x3ff00000 && lx == 0)
            {
                return 1.0;
            }

            if (double.IsNaN(x) || double.IsNaN(y))
            {
                return NaN;
            }

            // Whether y is whole, where x is negative: 0 not, 1 odd, 2 even.
            int whole = 0;
            if (hx < 0)
            {
                if (iy >= 0x43400000)
                {
                    whole = 2;
                }
                else if (iy >= 0x3ff00000)
                {
                    int place = (iy >> 20) - 0x3ff;
                    if (place > 20)
                    {
                        uint top = ly >> (52 - place);
                        if ((top << (52 - place)) == ly)
                        {
                            whole = 2 - (int)(top & 1);
                        }
                    }
                    else if (ly == 0)
                    {
                        int top = iy >> (20 - place);
                        if ((top << (20 - place)) == iy)
                        {
                            whole = 2 - (top & 1);
                        }
                    }
                }
            }

            if (ly == 0)
            {
                if (iy == 0x7ff00000)
                {
                    if (ix == 0x3ff00000 && lx == 0)
                    {
                        return 1.0;
                    }

                    if (ix >= 0x3ff00000)
                    {
                        return hy >= 0 ? y : 0.0;
                    }

                    return hy < 0 ? -y : 0.0;
                }

                if (iy == 0x3ff00000)
                {
                    return hy < 0 ? 1.0 / x : x;
                }

                if (hy == 0x40000000)
                {
                    return x * x;
                }

                if (hy == 0x3fe00000 && hx >= 0)
                {
                    return SimMath.Sqrt(x);
                }
            }

            double ax = Fabs(x);
            double z;
            if (lx == 0 && (ix == 0x7ff00000 || ix == 0 || ix == 0x3ff00000))
            {
                // x is nothing, infinite or one, either sign.
                z = ax;
                if (hy < 0)
                {
                    z = 1.0 / z;
                }

                if (hx < 0)
                {
                    if (ix == 0x3ff00000 && whole == 0)
                    {
                        return NaN;
                    }

                    if (whole == 1)
                    {
                        z = -z;
                    }
                }

                return z;
            }

            if (hx < 0 && whole == 0)
            {
                return NaN;
            }

            double sign = hx < 0 && whole == 1 ? -1.0 : 1.0;
            double t;
            double t1;
            double t2;
            double u;
            double v;
            double w;
            double r;
            int n;
            int j;
            int k;
            if (iy > 0x41e00000)
            {
                // |y| over 2^31.
                if (iy > 0x43f00000)
                {
                    if (ix <= 0x3fefffff)
                    {
                        return hy < 0 ? double.PositiveInfinity : 0.0;
                    }

                    if (ix >= 0x3ff00000)
                    {
                        return hy > 0 ? double.PositiveInfinity : 0.0;
                    }
                }

                if (ix < 0x3fefffff)
                {
                    return hy < 0 ? sign * double.PositiveInfinity : sign * 0.0;
                }

                if (ix > 0x3ff00000)
                {
                    return hy > 0 ? sign * double.PositiveInfinity : sign * 0.0;
                }

                // x within 2^-20 of one: its logarithm from x − x²/2 + x³/3 − x⁴/4. t has
                // thirty-two bits at most, so its product with InvLn2High is exact.
                t = ax - 1.0;
                w = (t * t) * (0.5 - (t * (0.3333333333333333333333 - (t * 0.25))));
                u = InvLn2High * t;
                v = (t * InvLn2Low) - (w * InvLn2);
                t1 = ClearLow(u + v);
                t2 = v - (t1 - u);
            }
            else
            {
                n = 0;
                if (ix < 0x00100000)
                {
                    ax *= Two53;
                    n -= 53;
                    ix = High(ax);
                }

                n += (ix >> 20) - 0x3ff;
                j = ix & 0x000fffff;
                ix = j | 0x3ff00000;
                if (j <= 0x3988E)
                {
                    // Under √(3/2).
                    k = 0;
                }
                else if (j < 0xBB67A)
                {
                    // Under √3.
                    k = 1;
                }
                else
                {
                    k = 0;
                    n += 1;
                    ix -= 0x00100000;
                }

                ax = FromWords(ix, Low(ax));
                double bp = k == 0 ? 1.0 : 1.5;

                // ss = sHigh + sLow = (x − 1)/(x + 1), or (x − 1.5)/(x + 1.5).
                u = ax - bp;
                v = 1.0 / (ax + bp);
                double ss = u * v;
                double sHigh = ClearLow(ss);
                double tHigh = FromWords(((ix >> 1) | 0x20000000) + 0x00080000 + (k << 18), 0);
                double tLow = ax - (tHigh - bp);
                double sLow = v * ((u - (sHigh * tHigh)) - (sHigh * tLow));

                // The logarithm of ax.
                double s2 = ss * ss;
                r = s2 * s2 * (L1 + (s2 * (L2 + (s2 * (L3 + (s2 * (L4 + (s2 * (L5 + (s2 * L6))))))))));
                r += sLow * (sHigh + ss);
                s2 = sHigh * sHigh;
                tHigh = ClearLow(3.0 + s2 + r);
                tLow = r - ((tHigh - 3.0) - s2);
                u = sHigh * tHigh;
                v = (sLow * tHigh) + (tLow * ss);
                double pHigh = ClearLow(u + v);
                double pLow = v - (pHigh - u);
                double zHigh = CpHigh * pHigh;
                double zLow = (CpLow * pHigh) + (pLow * Cp) + (k == 0 ? 0.0 : DpLow);

                // log2(ax) = n + dpHigh + zHigh + zLow.
                double dpHigh = k == 0 ? 0.0 : DpHigh;
                t = n;
                t1 = ClearLow(((zHigh + zLow) + dpHigh) + t);
                t2 = zLow - (((t1 - t) - dpHigh) - zHigh);
            }

            // y in two parts, times t1 + t2.
            double y1 = ClearLow(y);
            double low = ((y - y1) * t1) + (y * t2);
            double high = y1 * t1;
            z = low + high;
            j = High(z);
            uint i = Low(z);
            if (j >= 0x40900000)
            {
                // 1024 and over: past the greatest double.
                if (j != 0x40900000 || i != 0)
                {
                    return sign * double.PositiveInfinity;
                }

                if (low + Ovt > z - high)
                {
                    return sign * double.PositiveInfinity;
                }
            }
            else if ((j & 0x7fffffff) >= 0x4090cc00)
            {
                // −1075 and under: nothing.
                if (j != unchecked((int)0xc090cc00) || i != 0)
                {
                    return sign * 0.0;
                }

                if (low <= z - high)
                {
                    return sign * 0.0;
                }
            }

            // Two to the power high + low.
            int abs = j & 0x7fffffff;
            k = (abs >> 20) - 0x3ff;
            n = 0;
            if (abs > 0x3fe00000)
            {
                n = j + (0x00100000 >> (k + 1));
                k = ((n & 0x7fffffff) >> 20) - 0x3ff;
                t = FromWords(n & ~(0x000fffff >> k), 0);
                n = ((n & 0x000fffff) | 0x00100000) >> (20 - k);
                if (j < 0)
                {
                    n = -n;
                }

                high -= t;
            }

            t = ClearLow(low + high);
            u = t * Lg2High;
            v = ((low - (t - high)) * Lg2) + (t * Lg2Low);
            z = u + v;
            w = v - (z - u);
            t = z * z;
            t1 = z - (t * (P1 + (t * (P2 + (t * (P3 + (t * (P4 + (t * P5)))))))));
            r = ((z * t1) / (t1 - 2.0)) - (w + (z * w));
            z = 1.0 - (r - z);
            j = High(z) + (n << 20);
            z = (j >> 20) <= 0 ? Scalbn(z, n) : FromWords(j, Low(z));
            return sign * z;
        }

        /// <summary>The sine of x + y, both small: x within π/4, y its tail.</summary>
        private static double KernelSin(double x, double y, bool tail)
        {
            double z = x * x;
            double v = z * x;
            double r = S2 + (z * (S3 + (z * (S4 + (z * (S5 + (z * S6)))))));
            if (!tail)
            {
                return x + (v * (S1 + (z * r)));
            }

            return x - (((z * ((0.5 * y) - (v * r))) - y) - (v * S1));
        }

        /// <summary>The cosine of x + y, both small.</summary>
        private static double KernelCos(double x, double y)
        {
            double z = x * x;
            double w = z * z;
            double r = (z * (C1 + (z * (C2 + (z * C3))))) + ((w * w) * (C4 + (z * (C5 + (z * C6)))));
            double hz = 0.5 * z;
            w = 1.0 - hz;
            return w + (((1.0 - w) - hz) + ((z * r) - (x * y)));
        }

        /// <summary>The tangent of x + y, both small, for iy 1; for iy −1, −1 over it.</summary>
        private static double KernelTan(double x, double y, int iy)
        {
            int hx = High(x);
            int ix = hx & 0x7fffffff;
            double z;
            double w;
            double v;
            double r;
            double s;
            if (ix < 0x3e300000)
            {
                // Under 2^-28.
                if (ix == 0 && Low(x) == 0 && iy == -1)
                {
                    return 1.0 / Fabs(x);
                }

                if (iy == 1)
                {
                    return x;
                }

                w = x + y;
                z = ClearLow(w);
                v = y - (z - x);
                double a = -1.0 / w;
                double t = ClearLow(a);
                s = 1.0 + (t * z);
                return t + (a * (s + (t * v)));
            }

            bool big = ix >= 0x3FE59428;
            if (big)
            {
                // 0.6744 and over: from π/4 − x.
                if (hx < 0)
                {
                    x = -x;
                    y = -y;
                }

                z = PiOver4 - x;
                w = PiOver4Low - y;
                x = z + w;
                y = 0.0;
            }

            z = x * x;
            w = z * z;
            r = T1 + (w * (T3 + (w * (T5 + (w * (T7 + (w * (T9 + (w * T11)))))))));
            v = z * (T2 + (w * (T4 + (w * (T6 + (w * (T8 + (w * (T10 + (w * T12))))))))));
            s = z * x;
            r = y + (z * ((s * (r + v)) + y));
            r += T0 * s;
            w = x + r;
            if (big)
            {
                v = iy;
                return (1 - ((hx >> 30) & 2)) * (v - (2.0 * (x - (((w * w) / (w + v)) - r))));
            }

            if (iy == 1)
            {
                return w;
            }

            // −1 over x + r, to the last place.
            {
                z = ClearLow(w);
                v = r - (z - x);
                double a = -1.0 / w;
                double t = ClearLow(a);
                s = 1.0 + (t * z);
                return t + (a * (s + (t * v)));
            }
        }

        /// <summary>
        /// An angle past π/4 as a count of quarter turns and what is left of it within π/4,
        /// in two parts: the count's last three bits and its sign are given.
        /// </summary>
        private static int RemPiOver2(double x, out double y0, out double y1)
        {
            int hx = High(x);
            int ix = hx & 0x7fffffff;
            if (ix < 0x413921fb)
            {
                // Under 2^20 quarter turns: π/2 in parts, as many as the cancellation asks.
                double fn = ((x * InvPiOver2) + Rounder) - Rounder;
                int n = (int)fn;
                double r = x - (fn * PiOver2A);
                double w = fn * PiOver2ATail;
                int j = ix >> 20;
                y0 = r - w;
                int i = j - ((High(y0) >> 20) & 0x7ff);
                if (i > 16)
                {
                    double t = r;
                    w = fn * PiOver2B;
                    r = t - w;
                    w = (fn * PiOver2BTail) - ((t - r) - w);
                    y0 = r - w;
                    i = j - ((High(y0) >> 20) & 0x7ff);
                    if (i > 49)
                    {
                        t = r;
                        w = fn * PiOver2C;
                        r = t - w;
                        w = (fn * PiOver2CTail) - ((t - r) - w);
                        y0 = r - w;
                    }
                }

                y1 = (r - y0) - w;
                return n;
            }

            // |x| as three numbers of twenty-four bits, the first whole.
            int e0 = (ix >> 20) - 1046;
            double z = FromWords(ix - (e0 << 20), Low(x));
            double[] tx = new double[3];
            for (int i = 0; i < 2; i++)
            {
                tx[i] = (int)z;
                z = (z - tx[i]) * Two24;
            }

            tx[2] = z;
            int nx = 3;
            while (tx[nx - 1] == 0.0)
            {
                nx--;
            }

            int turns = KernelRemPiOver2(tx, nx, e0, out double ty0, out double ty1);
            if (hx < 0)
            {
                y0 = -ty0;
                y1 = -ty1;
                return -turns;
            }

            y0 = ty0;
            y1 = ty1;
            return turns;
        }

        /// <summary>
        /// Payne and Hanek's reduction: x, as nx numbers of twenty-four bits scaled by 2^e0,
        /// times as much of 2/π as its size asks, the whole quarter turns dropped.
        /// </summary>
        private static int KernelRemPiOver2(double[] x, int nx, int e0, out double y0, out double y1)
        {
            const int jk = 4;
            int[] iq = new int[20];
            double[] f = new double[20];
            double[] fq = new double[20];
            double[] q = new double[20];
            int jx = nx - 1;
            int jv = (e0 - 3) / 24;
            if (jv < 0)
            {
                jv = 0;
            }

            int q0 = e0 - (24 * (jv + 1));
            int j = jv - jx;
            int m = jx + jk;
            double fw;
            for (int i = 0; i <= m; i++, j++)
            {
                f[i] = j < 0 ? 0.0 : TwoOverPi[j];
            }

            for (int i = 0; i <= jk; i++)
            {
                fw = 0.0;
                for (j = 0; j <= jx; j++)
                {
                    fw += x[j] * f[jx + i - j];
                }

                q[i] = fw;
            }

            int jz = jk;
            double z;
            int n;
            int ih;
            while (true)
            {
                // q into whole numbers of twenty-four bits, the last first.
                z = q[jz];
                for (int i = 0, at = jz; at > 0; i++, at--)
                {
                    fw = (int)(TwoM24 * z);
                    iq[i] = (int)(z - (Two24 * fw));
                    z = q[at - 1] + fw;
                }

                z = Scalbn(z, q0);
                z -= 8.0 * SimMath.Floor(z * 0.125);
                n = (int)z;
                z -= n;
                ih = 0;
                if (q0 > 0)
                {
                    int i = iq[jz - 1] >> (24 - q0);
                    n += i;
                    iq[jz - 1] -= i << (24 - q0);
                    ih = iq[jz - 1] >> (23 - q0);
                }
                else if (q0 == 0)
                {
                    ih = iq[jz - 1] >> 23;
                }
                else if (z >= 0.5)
                {
                    ih = 2;
                }

                if (ih > 0)
                {
                    // Over a half: one more turn, and what is left taken from one.
                    n += 1;
                    int carry = 0;
                    for (int i = 0; i < jz; i++)
                    {
                        int part = iq[i];
                        if (carry == 0)
                        {
                            if (part != 0)
                            {
                                carry = 1;
                                iq[i] = 0x1000000 - part;
                            }
                        }
                        else
                        {
                            iq[i] = 0xffffff - part;
                        }
                    }

                    if (q0 == 1)
                    {
                        iq[jz - 1] &= 0x7fffff;
                    }
                    else if (q0 == 2)
                    {
                        iq[jz - 1] &= 0x3fffff;
                    }

                    if (ih == 2)
                    {
                        z = 1.0 - z;
                        if (carry != 0)
                        {
                            z -= Scalbn(1.0, q0);
                        }
                    }
                }

                if (z != 0.0)
                {
                    break;
                }

                int any = 0;
                for (int i = jz - 1; i >= jk; i--)
                {
                    any |= iq[i];
                }

                if (any != 0)
                {
                    break;
                }

                // Everything cancelled: more of 2/π.
                int more = 1;
                while (iq[jk - more] == 0)
                {
                    more++;
                }

                for (int i = jz + 1; i <= jz + more; i++)
                {
                    f[jx + i] = TwoOverPi[jv + i];
                    fw = 0.0;
                    for (j = 0; j <= jx; j++)
                    {
                        fw += x[j] * f[jx + i - j];
                    }

                    q[i] = fw;
                }

                jz += more;
            }

            if (z == 0.0)
            {
                jz -= 1;
                q0 -= 24;
                while (iq[jz] == 0)
                {
                    jz--;
                    q0 -= 24;
                }
            }
            else
            {
                z = Scalbn(z, -q0);
                if (z >= Two24)
                {
                    fw = (int)(TwoM24 * z);
                    iq[jz] = (int)(z - (Two24 * fw));
                    jz += 1;
                    q0 += 24;
                    iq[jz] = (int)fw;
                }
                else
                {
                    iq[jz] = (int)z;
                }
            }

            fw = Scalbn(1.0, q0);
            for (int i = jz; i >= 0; i--)
            {
                q[i] = fw * iq[i];
                fw *= TwoM24;
            }

            for (int i = jz; i >= 0; i--)
            {
                fw = 0.0;
                for (int k = 0; k <= jk && k <= jz - i; k++)
                {
                    fw += PiOver2Parts[k] * q[i + k];
                }

                fq[jz - i] = fw;
            }

            fw = 0.0;
            for (int i = jz; i >= 0; i--)
            {
                fw += fq[i];
            }

            y0 = ih == 0 ? fw : -fw;
            fw = fq[0] - fw;
            for (int i = 1; i <= jz; i++)
            {
                fw += fq[i];
            }

            y1 = ih == 0 ? fw : -fw;
            return n & 7;
        }

        /// <summary>A number times two to a whole power, rounded once.</summary>
        private static double Scalbn(double x, int n)
        {
            if (n > 1023)
            {
                x *= TwoTo1023;
                n -= 1023;
                if (n > 1023)
                {
                    x *= TwoTo1023;
                    n -= 1023;
                    if (n > 1023)
                    {
                        n = 1023;
                    }
                }
            }
            else if (n < -1022)
            {
                // 2^-1022 × 2^53, so a number that ends under the least normal one is rounded once.
                x *= TwoToMinus969;
                n += 1022 - 53;
                if (n < -1022)
                {
                    x *= TwoToMinus969;
                    n += 1022 - 53;
                    if (n < -1022)
                    {
                        n = -1022;
                    }
                }
            }

            return x * BitConverter.Int64BitsToDouble((long)(0x3ff + n) << 52);
        }

        private static int High(double x) => (int)(BitConverter.DoubleToInt64Bits(x) >> 32);

        private static uint Low(double x) => (uint)BitConverter.DoubleToInt64Bits(x);

        private static double FromWords(int high, uint low) => BitConverter.Int64BitsToDouble(((long)high << 32) | low);

        /// <summary>A number with the low half of its bits cleared.</summary>
        private static double ClearLow(double x) =>
            BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(x) & unchecked((long)0xFFFFFFFF00000000UL));

        private static double Fabs(double x) =>
            BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(x) & 0x7FFFFFFFFFFFFFFFL);
    }
}
