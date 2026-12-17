using ILGPU;
using ILGPU.Runtime;

using var accelerator = Benchmark.OpenGpu();
if (accelerator is null)
    return 1;

const int block = 16;
var naive = accelerator.Accelerator.LoadStreamKernel<ArrayView<float>, ArrayView<float>,
    ArrayView<float>, int>(Benchmark.Naive);
Console.WriteLine($"block: {block}x{block}");
Console.WriteLine("csv,N,kernel_ms,GFLOPS,correct");

bool allCorrect = true;
foreach (int n in Benchmark.Sizes)
{
    using var data = new MatrixCase(accelerator.Accelerator, n);
    var (ms, correct) = data.Run(block, naive);
    allCorrect &= correct;
    Console.WriteLine(FormattableString.Invariant(
        $"csv,{n},{ms:F3},{Benchmark.Gflops(n, ms):F1},{Benchmark.Result(correct)}"));
}
return allCorrect ? 0 : 1;
