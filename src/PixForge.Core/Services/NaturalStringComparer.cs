namespace PixForge.Core.Services;

public sealed class NaturalStringComparer : IComparer<string?>
{
    public static readonly NaturalStringComparer Instance = new();

    public int Compare(string? x, string? y)
    {
        if (ReferenceEquals(x, y)) return 0;
        if (x is null) return -1;
        if (y is null) return 1;

        int ix = 0, iy = 0;
        while (ix < x.Length && iy < y.Length)
        {
            char cx = x[ix];
            char cy = y[iy];

            if (char.IsDigit(cx) && char.IsDigit(cy))
            {
                // Skip leading zeros while tracking count for tie-breaking
                int zx = ix;
                while (ix < x.Length && x[ix] == '0') ix++;
                int zerosX = ix - zx;

                int zy = iy;
                while (iy < y.Length && y[iy] == '0') iy++;
                int zerosY = iy - zy;

                int nxStart = ix;
                while (ix < x.Length && char.IsDigit(x[ix])) ix++;
                int lenX = ix - nxStart;

                int nyStart = iy;
                while (iy < y.Length && char.IsDigit(y[iy])) iy++;
                int lenY = iy - nyStart;

                if (lenX != lenY)
                {
                    return lenX.CompareTo(lenY);
                }

                for (int k = 0; k < lenX; k++)
                {
                    int cmp = x[nxStart + k].CompareTo(y[nyStart + k]);
                    if (cmp != 0) return cmp;
                }

                if (zerosX != zerosY)
                {
                    return zerosX.CompareTo(zerosY);
                }
            }
            else
            {
                int cmp = char.ToUpperInvariant(cx).CompareTo(char.ToUpperInvariant(cy));
                if (cmp != 0) return cmp;
                ix++;
                iy++;
            }
        }

        return (x.Length - ix).CompareTo(y.Length - iy);
    }
}
