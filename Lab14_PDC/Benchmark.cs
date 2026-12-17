using System.Diagnostics;
using ILGPU;
using ILGPU.Runtime;

internal static class Benchmark
{
    internal static readonly int[] Sizes = [256, 512, 1024, 2048];

    internal static GpuSession? OpenGpu()
    {
        var context = Context.CreateDefault();
        foreach (var device in context)
            Console.WriteLine($"available: {device.Name} ({device.AcceleratorType})");

        Device? cuda = null;
        Device? openCl = null;
        foreach (var device in context)
        {
            if (device.AcceleratorType == AcceleratorType.Cuda)
                cuda ??= device;
            if (device.AcceleratorType == AcceleratorType.OpenCL)
                openCl ??= device;
        }

        var gpu = cuda ?? openCl;
        if (gpu is null)
        {
            context.Dispose();
            Console.Error.WriteLine("No CUDA or OpenCL accelerator detected.");
            return null;
        }

        try
        {
            return new GpuSession(context, gpu.CreateAccelerator(context));
        }
        catch
        {
            context.Dispose();
            throw;
        }
    }

    internal static void Naive(ArrayView<float> a, ArrayView<float> b,
        ArrayView<float> c, int n)
    {
        int row = Grid.GlobalIndex.Y;
        int col = Grid.GlobalIndex.X;
        if (row >= n || col >= n)
            return;

        float sum = 0;
        for (int k = 0; k < n; k++)
            sum += a[row * n + k] * b[k * n + col];

        c[row * n + col] = sum;
    }

    internal static double Gflops(int n, double ms) => 2.0 * n * n * n / (ms * 1e6);

    internal static string Result(bool correct) => correct ? "YES" : "NO";
}

internal sealed class GpuSession : IDisposable
{
    private readonly Context context;
    internal Accelerator Accelerator { get; }

    internal GpuSession(Context context, Accelerator accelerator)
    {
        this.context = context;
        Accelerator = accelerator;
        Console.WriteLine($"device: {accelerator.Name} ({accelerator.AcceleratorType})");
    }

    public void Dispose()
    {
        Accelerator.Dispose();
        context.Dispose();
    }
}

internal sealed class MatrixCase : IDisposable
{
    private const int Repetitions = 5;
    private readonly Accelerator accelerator;
    private readonly int n;
    private readonly float[] a;
    private readonly float[] b;
    private readonly MemoryBuffer1D<float, Stride1D.Dense> deviceA;
    private readonly MemoryBuffer1D<float, Stride1D.Dense> deviceB;
    private readonly MemoryBuffer1D<float, Stride1D.Dense> deviceC;

    internal MatrixCase(Accelerator accelerator, int n)
    {
        this.accelerator = accelerator;
        this.n = n;
        a = new float[n * n];
        b = new float[n * n];
        for (long i = 0; i < a.Length; i++)
        {
            a[i] = (i * 37 % 101) / 101f;
            b[i] = (i * 53 % 103) / 103f;
        }

        deviceA = accelerator.Allocate1D(a);
        deviceB = accelerator.Allocate1D(b);
        deviceC = accelerator.Allocate1D<float>(a.Length);
    }

    internal (double Milliseconds, bool Correct) Run(int block,
        Action<KernelConfig, ArrayView<float>, ArrayView<float>, ArrayView<float>, int> kernel)
    {
        int blocks = (n + block - 1) / block;
        var config = new KernelConfig(new Index2D(blocks, blocks), new Index2D(block, block));

        kernel(config, deviceA.View, deviceB.View, deviceC.View, n);
        accelerator.Synchronize();

        var timer = Stopwatch.StartNew();
        for (int rep = 0; rep < Repetitions; rep++)
            kernel(config, deviceA.View, deviceB.View, deviceC.View, n);
        accelerator.Synchronize();
        timer.Stop();

        return (timer.Elapsed.TotalMilliseconds / Repetitions, Verify(deviceC.GetAsArray1D()));
    }

    private bool Verify(float[] result)
    {
        int sampleRows = Math.Min(16, n);
        for (int sample = 0; sample < sampleRows; sample++)
        {
            int row = sample * n / sampleRows;
            for (int col = 0; col < n; col++)
            {
                double reference = 0.0;
                for (int k = 0; k < n; k++)
                    reference += (double)a[row * n + k] * b[k * n + col];

                float actual = result[row * n + col];
                if (!float.IsFinite(actual) ||
                    Math.Abs(reference - actual) > 1e-3 * (1.0 + Math.Abs(reference)))
                    return false;
            }
        }
        return true;
    }

    public void Dispose()
    {
        deviceC.Dispose();
        deviceB.Dispose();
        deviceA.Dispose();
    }
}
