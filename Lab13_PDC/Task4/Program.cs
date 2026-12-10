// BlockSweep.cs - Lab 13, Task 4: kernel time versus block size (ILGPU)

using System;
using System.Diagnostics;
using ILGPU;
using ILGPU.Runtime;

const int N = 1 << 24, Reps = 100;
int[] sizes = { 32, 128, 256, 512, 1024 };

static void VecAdd(ArrayView<float> a, ArrayView<float> b, ArrayView<float> c)
{
    int i = Grid.GlobalIndex.X;
    if (i < c.Length) c[i] = a[i] + b[i];
}

var hostA = new float[N]; var hostB = new float[N];
for (int i = 0; i < N; i++) { hostA[i] = i * 0.5f; hostB[i] = (N - i) * 0.25f; }

using var context = Context.CreateDefault();
using var acc = context.GetPreferredDevice(preferCPU: false).CreateAccelerator(context);
var kernel = acc.LoadStreamKernel<ArrayView<float>, ArrayView<float>, ArrayView<float>>(VecAdd);
using var dA = acc.Allocate1D(hostA);
using var dB = acc.Allocate1D(hostB);
using var dC = acc.Allocate1D<float>(N);

Console.WriteLine($"device: {acc.Name} ({acc.AcceleratorType}), n={N}, {Reps} launches per block size");
Console.WriteLine("csv,block_size,grid_size,kernel_ms,bandwidth_GBps,correct");
foreach (int threads in sizes)
{
    if (threads > acc.MaxNumThreadsPerGroup)
    {
        Console.WriteLine($"# block size {threads} skipped: this device allows at most {acc.MaxNumThreadsPerGroup} threads per group");
        continue;
    }
    int blocks = (N + threads - 1) / threads;
    kernel(new KernelConfig(blocks, threads), dA.View, dB.View, dC.View); // warm-up
    acc.Synchronize();

    // time Reps launches with a Stopwatch (synchronize before stopping), divide by Reps
    dC.MemSetToZero();                                      // so the check sees this block size's result
    acc.Synchronize();
    var sw = Stopwatch.StartNew();
    for (int r = 0; r < Reps; r++)
        kernel(new KernelConfig(blocks, threads), dA.View, dB.View, dC.View);
    acc.Synchronize();                                      // launches are asynchronous: wait for all of them
    double ms = sw.Elapsed.TotalMilliseconds / Reps;

    float[] c = dC.GetAsArray1D();
    long bad = 0;
    for (int i = 0; i < N; i++) if (Math.Abs(c[i] - (hostA[i] + hostB[i])) > 1e-5f) bad++;
    Console.WriteLine($"csv,{threads},{blocks},{ms:F4},{3.0 * N * 4 / (ms * 1e6):F1}," +
                      $"{(bad == 0 ? "YES" : "NO")}");
}