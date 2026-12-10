// ThreadIndex.cs - Lab 13, Task 1: list every thread's global index (ILGPU)

using System;
using ILGPU;
using ILGPU.Runtime;

int Blocks = args.Length > 0 ? int.Parse(args[0]) : 3;     // number of groups (CUDA: blocks)
int Threads = args.Length > 1 ? int.Parse(args[1]) : 4;    // threads per group
int Total = Blocks * Threads;

using var context = Context.CreateDefault();
Device device = context.GetPreferredDevice(preferCPU: false);
using var accelerator = device.CreateAccelerator(context);
Console.WriteLine($"device: {accelerator.Name} ({accelerator.AcceleratorType})");
Console.WriteLine($"warp size: {accelerator.WarpSize}");
Console.WriteLine($"launch: {Blocks} blocks x {Threads} threads = {Total} threads");

// Each thread writes its own indices; the host prints them afterwards.
static void WhoAmI(ArrayView<int> blockOut, ArrayView<int> threadOut, ArrayView<int> globalOut)
{
    // global index = block index * threads per block + thread index within the block
    int gid = Grid.IdxX * Group.DimX + Group.IdxX;
    blockOut[gid] = Grid.IdxX;
    threadOut[gid] = Group.IdxX;
    globalOut[gid] = gid;
}

var kernel =
    accelerator.LoadStreamKernel<ArrayView<int>, ArrayView<int>, ArrayView<int>>(WhoAmI);

using var bBuf = accelerator.Allocate1D<int>(Total);
using var tBuf = accelerator.Allocate1D<int>(Total);
using var gBuf = accelerator.Allocate1D<int>(Total);

// launch with Blocks groups of Threads threads, then wait until every thread has finished
kernel(new KernelConfig(Blocks, Threads), bBuf.View, tBuf.View, gBuf.View);
accelerator.Synchronize();

int[] b = bBuf.GetAsArray1D(), t = tBuf.GetAsArray1D(), g = gBuf.GetAsArray1D();
for (int i = 0; i < Total; i++)
{
    int warp = t[i] / accelerator.WarpSize;
    Console.WriteLine($"block {b[i]} thread {t[i]} -> global {g[i],2} (warp {warp})");
}

// check: every global index 0..Total-1 must appear exactly once
var seen = new int[Total];
foreach (int x in g) if (x >= 0 && x < Total) seen[x]++;
bool once = Array.TrueForAll(seen, c => c == 1);
Console.WriteLine($"each index 0..{Total - 1} exactly once: {(once ? "YES" : "NO")}");