using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace FrutigerAero
{
    /// <summary>
    /// The arithmetic of Aero Calculator, without a window. Keys go in one at a time, as on a real calculator. Standard mode works from left to right;
    /// the scientific and programmer modes respect the order of operations, as the calculator of Windows does.
    /// </summary>
    public sealed class Calculator
    {
        public enum Kind { Standard, Scientific, Programmer }
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public Kind Mode { get; private set; } public bool Radians, Error; public int Base { get; private set; } = 10; public int Bits { get; private set; } = 64; public double Memory; public bool HasMemory;
        readonly List<double> _v = new List<double>(); readonly List<string> _o = new List<string>(); readonly List<long> _iv = new List<long>(); readonly List<string> _trail = new List<string>(); string _entry = "0", _message; bool _typing, _fresh = true; double _d; long _i; string _lastOp; double _lastD; long _lastI;
        /// <summary>Finished sums, newest first.</summary>
        public readonly List<KeyValuePair<string, string>> History = new List<KeyValuePair<string, string>>();
        public string Trail => string.Join(" ", _trail);
        public int OpenBrackets => _o.Count(x => x == "(");
        bool P => Mode == Kind.Programmer;

        public void SetMode(Kind k) { if (k == Mode) return; double now = P ? _i : _typing ? Entered() : _d; Mode = k; Clear(); if (k == Kind.Programmer) { _i = Math.Abs(now) < 9e18 ? Wrap((long)now) : 0; Base = 10; } else _d = now; }
        public void SetBase(int b) { if (!P) return; Commit(); Base = b; }
        public void SetBits(int b) { if (!P) return; Commit(); Bits = b; _i = Wrap(_i); }
        long Wrap(long v) => Bits == 64 ? v : Bits == 32 ? (int)v : Bits == 16 ? (short)v : (sbyte)v;

        // --- what is shown ------------------------------------------------------------------------------------------
        public string Display => Error ? _message : _typing ? P ? Group(_entry) : Grouped(_entry) : P ? Group(Write(_i, Base)) : Format(_d);
        public string InBase(int b) => Group(Write(P ? _typing ? Read(_entry, Base) : _i : 0, b), b);
        string Write(long v, int b)
        {
            if (b == 10) return v.ToString(Inv); ulong u = (ulong)v; if (Bits < 64) u &= (1UL << Bits) - 1; if (u == 0) return "0"; var s = ""; while (u > 0) { s = "0123456789ABCDEF"[(int)(u % (ulong)b)] + s; u /= (ulong)b; } return s;
        }
        long Read(string s, int b) { if (b == 10) return long.TryParse(s, NumberStyles.AllowLeadingSign, Inv, out var r) ? Wrap(r) : 0; ulong u = 0; foreach (var c in s.TrimStart('-')) u = unchecked(u * (ulong)b + (ulong)"0123456789ABCDEF".IndexOf(c)); return Wrap(unchecked((long)u)); }
        string Group(string s, int b = 0) { b = b == 0 ? Base : b; int n = b == 10 || b == 8 ? 3 : 4; var neg = s.StartsWith("-"); if (neg) s = s.Substring(1); var r = ""; for (int i = 0; i < s.Length; i++) { if (i > 0 && (s.Length - i) % n == 0) r += b == 10 ? CultureInfo.CurrentCulture.NumberFormat.NumberGroupSeparator : " "; r += s[i]; } return (neg ? "-" : "") + r; }
        static string Grouped(string raw)
        {
            var nf = CultureInfo.CurrentCulture.NumberFormat; var e = ""; int x = raw.IndexOf('E'); if (x >= 0) { e = raw.Substring(x).Replace("E", "e"); raw = raw.Substring(0, x); } int dot = raw.IndexOf('.'); var whole = dot < 0 ? raw : raw.Substring(0, dot); var neg = whole.StartsWith("-"); if (neg) whole = whole.Substring(1);
            var r = ""; for (int i = 0; i < whole.Length; i++) { if (i > 0 && (whole.Length - i) % 3 == 0) r += nf.NumberGroupSeparator; r += whole[i]; } return (neg ? "-" : "") + r + (dot < 0 ? "" : nf.NumberDecimalSeparator + raw.Substring(dot + 1)) + e;
        }
        static string Raw(double d)
        {
            if (d == 0) return "0"; var a = Math.Abs(d); var s = d.ToString("G15", Inv); if (a >= 1e-9 && a < 1e16 && s.Contains("E")) s = ((decimal)d).ToString("0.###############################", Inv); return s.Replace("E+", "E+");
        }
        public static string Format(double d) => Grouped(Raw(d));
        /// <summary>The value as a program or person elsewhere would type it, for copying.</summary>
        public string Plain => Error ? "" : P ? _typing ? _entry : Write(_i, Base) : (_typing ? _entry : Raw(_d)).Replace(".", CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator);

        // --- keys ---------------------------------------------------------------------------------------------------
        public void Clear() { _v.Clear(); _iv.Clear(); _o.Clear(); _trail.Clear(); _entry = "0"; _typing = false; _fresh = true; _d = 0; _i = 0; Error = false; _lastOp = null; }
        double Entered() => double.TryParse(_entry.EndsWith("E+") || _entry.EndsWith("E-") ? _entry.Substring(0, _entry.Length - 2) : _entry, NumberStyles.Float, Inv, out var r) ? r : 0;
        void Commit() { if (!_typing) return; if (P) _i = Read(_entry, Base); else _d = Entered(); _typing = false; }
        void Fail(string m) { Error = true; _message = m; _typing = false; _v.Clear(); _iv.Clear(); _o.Clear(); _trail.Clear(); }
        bool Digit(string k) => k.Length == 1 && "0123456789ABCDEF".IndexOf(k[0]) is int n && n >= 0 && n < (P ? Base : 10);

        public void Press(string k)
        {
            bool hexC = k == "hexC"; if (hexC) k = "C"; if (Error) { Clear(); if (!Digit(k) && k != ".") return; }
            if (Digit(k) && (hexC || k != "C")) { Type(k); return; } if (hexC) return;
            switch (k)
            {
                case ".": if (P) return; if (!_typing) { _entry = "0."; _typing = true; _fresh = false; } else if (!_entry.Contains(".") && !_entry.Contains("E")) _entry += "."; return;
                case "EE": if (P) return; if (!_typing) { _entry = _d == 0 ? "0" : Raw(_d); _typing = true; } if (!_entry.Contains("E")) _entry += "E+"; return;
                case "back": if (!_typing) return; _entry = _entry.EndsWith("E+") || _entry.EndsWith("E-") ? _entry.Substring(0, _entry.Length - 2) : _entry.Substring(0, _entry.Length - 1); if (_entry.Length == 0 || _entry == "-") _entry = "0"; return;
                case "C": Clear(); return;
                case "CE": _entry = "0"; _typing = false; _d = 0; _i = 0; _fresh = true; return;
                case "neg": if (_typing) { int e = _entry.IndexOf('E'); if (P) { _i = Wrap(-Read(_entry, Base)); _typing = false; _fresh = false; } else if (e >= 0 && e + 1 < _entry.Length) _entry = _entry.Substring(0, e + 1) + (_entry[e + 1] == '-' ? "+" : "-") + _entry.Substring(e + 2); else _entry = _entry.StartsWith("-") ? _entry.Substring(1) : _entry == "0" ? "0" : "-" + _entry; } else { _d = -_d; _i = Wrap(unchecked(-_i)); _fresh = false; } return;
                case "MC": HasMemory = false; Memory = 0; return;
                case "MR": if (!HasMemory) return; _typing = false; _fresh = false; _d = Memory; if (P) _i = Wrap((long)Math.Max(-9.2e18, Math.Min(9.2e18, Memory))); return;
                case "MS": Commit(); Memory = P ? _i : _d; HasMemory = true; _fresh = true; return;
                case "M+": case "M-": Commit(); Memory += (k == "M+" ? 1 : -1) * (P ? _i : _d); HasMemory = true; _fresh = true; return;
                case "(": if (Mode == Kind.Standard) return; _o.Add("("); _trail.Add("("); _typing = false; _fresh = true; _d = 0; _i = 0; return;
                case ")": Close(); return;
                case "=": Equals(); return;
                case "pi": Put(Math.PI); return; case "e": Put(Math.E); return;
                case "%": Percent(); return;
            }
            if (Binary(k)) Operator(k); else Function(k);
        }
        void Put(double d) { if (P) return; _d = d; _typing = false; _fresh = false; }
        void Type(string k)
        {
            if (!_typing) { _entry = k; _typing = true; _fresh = false; return; } if (_entry == "0") { _entry = k; return; } if (_entry == "-0") { _entry = "-" + k; return; }
            if (P) { var next = _entry + k; if (Base == 10 ? !long.TryParse(next, NumberStyles.AllowLeadingSign, Inv, out var r) || Wrap(r) != r : (Base == 16 ? next.Length * 4 : Base == 2 ? next.Length : (next.Length - 1) * 3 + (next[0] < '2' ? 1 : next[0] < '4' ? 2 : 3)) > Bits) return; _entry = next; return; }
            int e = _entry.IndexOf('E'); if (e >= 0) { if (_entry.Length - e - 2 < 3) _entry += k; return; } if (_entry.Count(char.IsDigit) < 16) _entry += k;
        }

        static bool Binary(string k) => k == "+" || k == "-" || k == "*" || k == "/" || k == "pow" || k == "root" || k == "mod" || k == "and" || k == "or" || k == "xor" || k == "lsh" || k == "rsh";
        int Rank(string o) { if (o == "(") return -1; if (Mode == Kind.Standard) return 1; switch (o) { case "or": return 1; case "xor": return 2; case "and": return 3; case "lsh": case "rsh": return 4; case "+": case "-": return 5; case "*": case "/": case "mod": return 6; default: return 7; } }
        public static string Sign(string o) { switch (o) { case "*": return "×"; case "/": return "÷"; case "-": return "−"; case "pow": return "^"; case "root": return "yroot"; case "mod": return "Mod"; case "and": return "And"; case "or": return "Or"; case "xor": return "Xor"; case "lsh": return "Lsh"; case "rsh": return "Rsh"; default: return o; } }
        string Now => P ? Group(Write(_i, Base)) : Format(_d);
        void Operator(string k)
        {
            Commit(); _lastOp = null; bool closed = _trail.Count > 0 && _trail[_trail.Count - 1] == ")";
            if (_fresh && _trail.Count > 0 && _o.Count > 0 && _o[_o.Count - 1] != "(" && !closed) { _o[_o.Count - 1] = k; _trail[_trail.Count - 1] = Sign(k); return; } // the last operator is replaced
            if (!closed) _trail.Add(Shown()); _func = null; Push(); while (_o.Count > 0 && Rank(_o[_o.Count - 1]) >= Rank(k)) if (!Reduce()) return; _o.Add(k); _trail.Add(Sign(k)); Top(); _fresh = true;
        }
        string _func; string Shown() => _func ?? Now;
        void Push() { _v.Add(_d); _iv.Add(_i); } void Top() { _d = _v[_v.Count - 1]; _i = _iv[_iv.Count - 1]; }
        bool Reduce()
        {
            var o = _o[_o.Count - 1]; _o.RemoveAt(_o.Count - 1); int n = _v.Count; if (n < 2) return true; double a = _v[n - 2], b = _v[n - 1]; long x = _iv[n - 2], y = _iv[n - 1]; _v.RemoveRange(n - 2, 2); _iv.RemoveRange(n - 2, 2); double r = 0; long i = 0; if (P) { if (!Whole(o, x, y, out i)) return false; } else if (!Real(o, a, b, out r)) return false; _v.Add(r); _iv.Add(i); return true;
        }
        bool Real(string o, double a, double b, out double r)
        {
            r = 0; switch (o) { case "+": case "-": case "*": r = Exact(o, a, b); break; case "/": if (b == 0) { Fail(a == 0 ? "Result is undefined" : "Cannot divide by zero"); return false; } r = a / b; break; case "pow": r = Math.Pow(a, b); break; case "root": r = a < 0 && Math.Abs(b % 2) == 1 ? -Math.Pow(-a, 1 / b) : Math.Pow(a, 1 / b); break; case "mod": if (b == 0) { Fail("Result is undefined"); return false; } r = a - b * Math.Floor(a / b); break; }
            return Fine(r);
        }
        /// <summary>Decimal arithmetic where the numbers fit, so that 0.1 + 0.2 is 0.3 and 1.1 × 3 has no tail.</summary>
        static double Exact(string o, double a, double b)
        {
            if (Math.Abs(a) < 1e13 && Math.Abs(b) < 1e13 && (a == 0 || Math.Abs(a) > 1e-10) && (b == 0 || Math.Abs(b) > 1e-10)) try { decimal x = (decimal)a, y = (decimal)b; return (double)(o == "+" ? x + y : o == "-" ? x - y : x * y); } catch (OverflowException) { } return o == "+" ? a + b : o == "-" ? a - b : a * b;
        }
        bool Fine(double r) { if (double.IsNaN(r)) { Fail("Invalid input"); return false; } if (double.IsInfinity(r)) { Fail("Overflow"); return false; } return true; }
        bool Whole(string o, long a, long b, out long r)
        {
            r = 0; if ((o == "/" || o == "mod") && b == 0) { Fail(o == "/" ? "Cannot divide by zero" : "Result is undefined"); return false; } int sh = (int)Math.Min(64, Math.Max(0, b)); ulong mask = Bits == 64 ? ulong.MaxValue : (1UL << Bits) - 1;
            unchecked { switch (o) { case "+": r = a + b; break; case "-": r = a - b; break; case "*": r = a * b; break; case "/": r = b == -1 ? -a : a / b; break; case "mod": r = b == -1 ? 0 : a % b; break; case "and": r = a & b; break; case "or": r = a | b; break; case "xor": r = a ^ b; break; case "lsh": r = sh >= Bits ? 0 : a << sh; break; case "rsh": r = sh >= Bits ? a < 0 ? -1 : 0 : a >> sh; break; } } r = Wrap(r); return true;
        }
        void Close()
        {
            if (OpenBrackets == 0) return; Commit(); bool closed = _trail.Count > 0 && _trail[_trail.Count - 1] == ")"; if (!closed) { _trail.Add(Shown()); Push(); } _func = null; while (_o.Count > 0 && _o[_o.Count - 1] != "(") if (!Reduce()) return; _o.RemoveAt(_o.Count - 1); _trail.Add(")"); Top(); _fresh = false; // the value stays on the stack until an operator or = uses it
        }
        void Equals()
        {
            Commit(); if (_o.Count == 0 && _trail.Count == 0)
            {
                if (_lastOp == null) { _fresh = true; return; } var t = Shown() + " " + Sign(_lastOp) + " " + (P ? Group(Write(_lastI, Base)) : Format(_lastD)); if (P) { if (!Whole(_lastOp, _i, _lastI, out var w)) return; _i = w; } else { if (!Real(_lastOp, _d, _lastD, out var r)) return; _d = r; } Keep(t); return; // = again repeats the last step
            }
            bool closed = _trail.Count > 0 && _trail[_trail.Count - 1] == ")"; if (!closed) { _trail.Add(Shown()); Push(); } while (_o.Contains("(")) { while (_o[_o.Count - 1] != "(") if (!Reduce()) return; _o.RemoveAt(_o.Count - 1); _trail.Add(")"); }
            if (_o.Count > 0) { _lastOp = _o[_o.Count - 1]; _lastD = _d; _lastI = _i; } while (_o.Count > 0) if (!Reduce()) return; Top(); var line = Trail; _v.Clear(); _iv.Clear(); _trail.Clear(); Keep(line);
        }
        void Keep(string t) { _func = null; _fresh = true; History.Insert(0, new KeyValuePair<string, string>(t + " =", Now)); if (History.Count > 60) History.RemoveAt(60); }
        void Percent() { if (P) return; Commit(); int n = _v.Count; var o = _o.Count > 0 ? _o[_o.Count - 1] : null; _d = n > 0 && (o == "+" || o == "-") ? _v[n - 1] * _d / 100 : _d / 100; _fresh = false; }

        void Function(string k)
        {
            var before = _typing ? P ? Group(_entry) : Grouped(_entry) : Shown(); Commit(); if (P) { if (k == "not") _i = Wrap(~_i); else if (k == "sq") _i = Wrap(unchecked(_i * _i)); else return; _func = k + "(" + before + ")"; _fresh = false; return; }
            double x = _d, r, a = Radians ? x : x * Math.PI / 180, back = Radians ? 1 : 180 / Math.PI;
            switch (k)
            {
                case "sqrt": r = Math.Sqrt(x); break; case "sq": r = Exact("*", x, x); break; case "cube": r = x * x * x; break; case "cbrt": r = x < 0 ? -Math.Pow(-x, 1 / 3.0) : Math.Pow(x, 1 / 3.0); r = Snap(r); break; case "inv": if (x == 0) { Fail("Cannot divide by zero"); return; } r = 1 / x; break;
                case "sin": r = Snap(Math.Sin(a)); break; case "cos": r = Snap(Math.Cos(a)); break; case "tan": if (Math.Abs(Math.Cos(a)) < 1e-15) { Fail("Invalid input"); return; } r = Snap(Math.Tan(a)); break; case "asin": r = Snap(Math.Asin(x) * back); break; case "acos": r = Snap(Math.Acos(x) * back); break; case "atan": r = Snap(Math.Atan(x) * back); break;
                case "sinh": r = Math.Sinh(x); break; case "cosh": r = Math.Cosh(x); break; case "tanh": r = Math.Tanh(x); break; case "ln": if (x <= 0) { Fail("Invalid input"); return; } r = Math.Log(x); break; case "log": if (x <= 0) { Fail("Invalid input"); return; } r = Snap(Math.Log10(x)); break; case "exp": r = Math.Exp(x); break; case "tenx": r = Math.Pow(10, x); break; case "int": r = Math.Truncate(x); break; case "abs": r = Math.Abs(x); break;
                case "fact": if (x < 0 || x != Math.Floor(x)) { Fail("Invalid input"); return; } if (x > 170) { Fail("Overflow"); return; } r = 1; for (int i = 2; i <= x; i++) r *= i; break;
                default: return;
            }
            if (!Fine(r)) return; _d = r; _fresh = false; var n = k == "sq" ? "sqr" : k == "inv" ? "1/" : k == "sqrt" ? "√" : k == "cbrt" ? "³√" : k == "tenx" ? "10^" : k; _func = n + "(" + before + ")";
        }
        static double Snap(double r) { var n = Math.Round(r, 14); return Math.Abs(r - n) < 2e-15 * Math.Max(1, Math.Abs(r)) ? n : r; }
    }

    /// <summary>Unit conversion: every unit as a multiple of one, temperatures through Kelvin.</summary>
    public static class Units
    {
        public static readonly KeyValuePair<string, KeyValuePair<string, double>[]>[] All =
        {
            K("Length", "Millimetres", .001, "Centimetres", .01, "Metres", 1, "Kilometres", 1000, "Inches", .0254, "Feet", .3048, "Yards", .9144, "Miles", 1609.344, "Nautical miles", 1852),
            K("Weight", "Milligrams", 1e-6, "Grams", .001, "Kilograms", 1, "Tonnes", 1000, "Ounces", .028349523125, "Pounds", .45359237, "Stone", 6.35029318), K("Temperature", "Celsius", 0, "Fahrenheit", 0, "Kelvin", 0),
            K("Area", "Square centimetres", 1e-4, "Square metres", 1, "Hectares", 1e4, "Square kilometres", 1e6, "Square inches", .00064516, "Square feet", .09290304, "Acres", 4046.8564224, "Square miles", 2589988.110336),
            K("Volume", "Millilitres", .001, "Litres", 1, "Cubic metres", 1000, "Teaspoons (US)", .00492892159375, "Fluid ounces (US)", .0295735295625, "Cups (US)", .2365882365, "Pints (UK)", .56826125, "Gallons (US)", 3.785411784, "Gallons (UK)", 4.54609),
            K("Speed", "Metres per second", 1, "Kilometres per hour", 1 / 3.6, "Miles per hour", .44704, "Knots", 1852 / 3600.0), K("Time", "Milliseconds", .001, "Seconds", 1, "Minutes", 60, "Hours", 3600, "Days", 86400, "Weeks", 604800, "Years", 31557600),
            K("Energy", "Joules", 1, "Kilojoules", 1000, "Calories", 4.184, "Kilocalories", 4184, "Watt-hours", 3600, "Kilowatt-hours", 3.6e6, "Electronvolts", 1.602176634e-19), K("Power", "Watts", 1, "Kilowatts", 1000, "Horsepower (metric)", 735.49875, "Horsepower (UK)", 745.69987158227022),
            K("Pressure", "Pascals", 1, "Kilopascals", 1000, "Bar", 1e5, "Atmospheres", 101325, "Millimetres of mercury", 133.322387415, "Pounds per square inch", 6894.757293168), K("Data", "Bytes", 1, "Kilobytes", 1e3, "Megabytes", 1e6, "Gigabytes", 1e9, "Terabytes", 1e12, "Kibibytes", 1024, "Mebibytes", 1048576, "Gibibytes", 1073741824, "Bits", .125), K("Angle", "Degrees", Math.PI / 180, "Radians", 1, "Gradians", Math.PI / 200),
        };
        static KeyValuePair<string, KeyValuePair<string, double>[]> K(string n, params object[] u) => new KeyValuePair<string, KeyValuePair<string, double>[]>(n, Enumerable.Range(0, u.Length / 2).Select(i => new KeyValuePair<string, double>((string)u[i * 2], Convert.ToDouble(u[i * 2 + 1]))).ToArray());
        public static double Convert1(string kind, string from, string to, double v)
        {
            if (kind == "Temperature") { double k = from == "Celsius" ? v + 273.15 : from == "Fahrenheit" ? (v + 459.67) * 5 / 9 : v; return Math.Round(to == "Celsius" ? k - 273.15 : to == "Fahrenheit" ? k * 9 / 5 - 459.67 : k, 10); }
            var u = All.First(x => x.Key == kind).Value; return v * u.First(x => x.Key == from).Value / u.First(x => x.Key == to).Value;
        }
    }
}
