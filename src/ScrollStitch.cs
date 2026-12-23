using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

internal enum StitchResult
{
    Added,
    Unchanged,
    NoOverlap,
    Limit
}

/// <summary>Setzt überlappende Aufnahmen desselben Bereichs zu einem langen Bild zusammen.</summary>
internal sealed class ScrollStitch : IDisposable
{
    private const int Columns = 18;

    private readonly List<Bitmap> strips = new List<Bitmap>();
    private readonly int width;
    private readonly int frameHeight;
    private readonly int maxHeight;
    private byte[] last;

    internal int Height { get; private set; }

    internal ScrollStitch(Bitmap first)
    {
        width = first.Width;
        frameHeight = first.Height;
        maxHeight = Math.Max(frameHeight, Math.Min(24000, 64000000 / width));
        last = Sample(first);
        strips.Add(first.Clone(new Rectangle(Point.Empty, first.Size), PixelFormat.Format24bppRgb));
        Height = frameHeight;
    }

    internal StitchResult Add(Bitmap next)
    {
        if (next.Width != width || next.Height != frameHeight)
            throw new ArgumentException("Die Größe des Aufnahmebereichs hat sich geändert.");

        byte[] sample = Sample(next);
        if (Score(last, sample, 0, false) <= 0.4) return StitchResult.Unchanged;

        int best = 0;
        double bestScore = Double.PositiveInfinity;
        double still = Score(last, sample, 0, true);
        int limit = Math.Min(frameHeight - 36, frameHeight * 86 / 100);
        var scores = new double[limit + 1];
        for (int shift = 1; shift <= limit; shift++)
        {
            double score = Score(last, sample, shift, true);
            scores[shift] = score;
            if (score < bestScore)
            {
                bestScore = score;
                best = shift;
            }
        }

        if (best == 0 || bestScore > 5 || !(bestScore + 0.75 < still)) return StitchResult.NoOverlap;

        // Eine zweite, fast ebenso gute Verschiebung bedeutet: nicht eindeutig.
        for (int shift = 1; shift <= limit; shift++)
            if (Math.Abs(shift - best) > 4 && scores[shift] <= bestScore + 0.65) return StitchResult.NoOverlap;

        if (Height + best > maxHeight) return StitchResult.Limit;

        strips.Add(next.Clone(new Rectangle(0, frameHeight - best, width, best), PixelFormat.Format24bppRgb));
        Height += best;
        last = sample;
        return StitchResult.Added;
    }

    internal Bitmap Render()
    {
        var output = new Bitmap(width, Height, PixelFormat.Format24bppRgb);
        try
        {
            using (Graphics graphics = Graphics.FromImage(output))
            {
                int y = 0;
                foreach (Bitmap strip in strips)
                {
                    graphics.DrawImageUnscaled(strip, 0, y);
                    y += strip.Height;
                }
            }
            return output;
        }
        catch
        {
            output.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        foreach (Bitmap strip in strips) strip.Dispose();
        strips.Clear();
    }

    private static double Score(byte[] earlier, byte[] later, int shift, bool ignoreBlank)
    {
        int rows = earlier.Length / Columns - shift;
        int step = Math.Max(2, rows / 145);
        int difference = 0;
        int counted = 0;
        for (int row = 0; row < rows; row += step)
        {
            int a = (row + shift) * Columns;
            int b = row * Columns;
            int rowDifference = 0;
            int contrast = 0;
            for (int column = 0; column < Columns; column++)
            {
                rowDifference += Math.Abs(earlier[a + column] - later[b + column]);
                if (column > 0)
                    contrast += Math.Abs(earlier[a + column] - earlier[a + column - 1])
                        + Math.Abs(later[b + column] - later[b + column - 1]);
            }
            if (ignoreBlank && contrast < 28) continue;
            difference += rowDifference;
            counted++;
        }
        if (counted < (ignoreBlank ? 5 : 1)) return Double.PositiveInfinity;
        return difference / (double)(counted * Columns);
    }

    private static byte[] Sample(Bitmap image)
    {
        var sample = new byte[image.Height * Columns];
        BitmapData data = image.LockBits(new Rectangle(Point.Empty, image.Size), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
        try
        {
            var row = new byte[image.Width * 3];
            for (int y = 0; y < image.Height; y++)
            {
                Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), row, 0, row.Length);
                for (int column = 0; column < Columns; column++)
                {
                    int x = (int)((column + 1L) * image.Width / (Columns + 1) * 3);
                    sample[y * Columns + column] = (byte)((29 * row[x] + 150 * row[x + 1] + 77 * row[x + 2]) >> 8);
                }
            }
        }
        finally
        {
            image.UnlockBits(data);
        }
        return sample;
    }
}
