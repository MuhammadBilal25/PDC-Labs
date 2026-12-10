// VecAdd.cs - Lab 13, Task 3: vector addition with explicit host-device transfers (ILGPU)

using System;
using System.Diagnostics;
using ILGPU;
using ILGPU.Runtime;

// optional first argument overrides the number of elements: dotnet run -c Release -- 1048576
int N = args.Length > 0 ? int.Parse(args[0]) : 1 << 24;
const int Threads = 256;

static void VecAdd(ArrayView<float> a, ArrayView<float> b, ArrayView<float> c)
{
    int i = Grid.GlobalIndex.X;
    // guard: the last block can contain threads beyond the end of the arrays
    if (i < c.Length)
        c[i] = a[i] + b[i];
}

var hostA = new float[N]; var hostB = new float[N]; var hostC = new float[N];
var reference = new float[N];
for (int i = 0; i < N; i++) { hostA[i] = i * 0.5f; hostB[i] = (N - i) * 0.25f; }

var sw = Stopwatch.StartNew();
for (int i = 0; i < N; i++) reference[i] = hostA[i] + hostB[i];
double cpuMs = sw.Elapsed.TotalMilliseconds;

using var context = Context.CreateDefault();
using var acc = context.GetPreferredDevice(preferCPU: false).CreateAccelerator(context);
Console.WriteLine($"device: {acc.Name} ({acc.AcceleratorType})");
var kernel = acc.LoadStreamKernel<ArrayView<float>, ArrayView<float>, ArrayView<float>>(VecAdd);

// allocate dA, dB, dC on the device and copy hostA and hostB to the device (H2D)
using var dA = acc.Allocate1D<float>(N);
using var dB = acc.Allocate1D<float>(N);
using var dC = acc.Allocate1D<float>(N);
acc.Synchronize();
sw.Restart();
dA.CopyFromCPU(hostA);
dB.CopyFromCPU(hostB);
acc.Synchronize();
double h2d = sw.Elapsed.TotalMilliseconds;

int blocks = (N + Threads - 1) / Threads;

// launch the kernel with the explicit configuration and wait for it to finish
kernel(new KernelConfig(blocks, Threads), dA.View, dB.View, dC.View);   // warm-up launch (first launch loads the kernel)
acc.Synchronize();
sw.Restart();
kernel(new KernelConfig(blocks, Threads), dA.View, dB.View, dC.View);   // timed launch
acc.Synchronize();
double ker = sw.Elapsed.TotalMilliseconds;

// copy dC back into hostC (D2H)
sw.Restart();
dC.CopyToCPU(hostC);
acc.Synchronize();
double d2h = sw.Elapsed.TotalMilliseconds;

long bad = 0;
for (int i = 0; i < N; i++) if (Math.Abs(hostC[i] - reference[i]) > 1e-5f) bad++;

Console.WriteLine($"[vecadd] n={N} threads/block={Threads} blocks={blocks} " +
                  $"correct={(bad == 0 ? "YES" : "NO")} (mismatches={bad})");
Console.WriteLine($" H2D : {h2d,8:F3} ms");
Console.WriteLine($" kernel : {ker,8:F3} ms");
Console.WriteLine($" D2H : {d2h,8:F3} ms");
Console.WriteLine($" GPU total (copies + kernel): {h2d + ker + d2h,8:F3} ms");
Console.WriteLine($" CPU : {cpuMs,8:F3} ms");
Console.WriteLine($" effective kernel bandwidth : {3.0 * N * 4 / (ker * 1e6):F1} GB/s");
Console.WriteLine($" H2D transfer rate : {2.0 * N * 4 / (h2d * 1e6):F1} GB/s");