namespace TinyAsrSharp.Internal;

/// <summary>Changes a sample rate with a Hann-windowed sinc low-pass filter.</summary>
internal static class Resampler
{
    /// <summary>Zero crossings of the sinc on each side of a sample.</summary>
    private const int ZeroCrossings = 16;

    public static float[] Resample(ReadOnlySpan<float> input, int from, int to)
    {
        // ratio from/to in lowest terms: the filter repeats every `up` output samples
        var divisor = GreatestCommonDivisor(from, to);
        int up = to / divisor, down = from / divisor;
        var cutoff = Math.Min(1.0, (double)to / from);
        var radius = (int)Math.Ceiling(ZeroCrossings / cutoff);
        var width = (2 * radius) + 1;
        var output = new float[checked((int)((((long)input.Length * up) + down - 1) / down))];
        var filters = new float[up][];

        for (var i = 0; i < output.Length; i++)
        {
            var position = (long)i * down;
            var center = position / up;
            var phase = (int)(position % up);
            var filter = filters[phase] ??= CreateFilter((double)phase / up, cutoff, radius, width);
            var first = center - radius;
            var sum = 0f;
            for (var k = (int)Math.Max(0, -first); k < width && first + k < input.Length; k++)
            {
                sum += input[(int)(first + k)] * filter[k];
            }

            output[i] = sum;
        }

        return output;
    }

    private static float[] CreateFilter(double offset, double cutoff, int radius, int width)
    {
        var filter = new float[width];
        var total = 0.0;
        for (var k = 0; k < width; k++)
        {
            var x = k - radius - offset;
            var window = Math.Abs(x) >= radius ? 0 : 0.5 + (0.5 * Math.Cos(Math.PI * x / radius));
            var angle = Math.PI * x * cutoff;
            var value = window * (angle == 0 ? 1 : Math.Sin(angle) / angle);
            filter[k] = (float)value;
            total += value;
        }

        for (var k = 0; k < width; k++)
        {
            filter[k] = (float)(filter[k] / total);
        }

        return filter;
    }

    private static int GreatestCommonDivisor(int a, int b)
    {
        while (b != 0)
        {
            (a, b) = (b, a % b);
        }

        return a;
    }
}
