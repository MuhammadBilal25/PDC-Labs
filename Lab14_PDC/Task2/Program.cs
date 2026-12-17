using ILGPU;
using ILGPU.Runtime;

const int defaultTile = 16;
int tile = defaultTile;
if (args.Length > 1 ||
    (args.Length == 1 && (!int.TryParse(args[0], out tile) || tile is not (8 or 16 or 32))))
{
    Console.Error.WriteLine("Usage: Task2 [8|16|32]");
    return 1;
}

using var accelerator = Benchmark.OpenGpu();
if (accelerator is null)
    return 1;

int threads = tile * tile;
int sharedBytes = 2 * threads * sizeof(float);
Console.WriteLine($"tile: {tile}x{tile}, threads: {threads}, shared bytes: {sharedBytes}");
if (threads > accelerator.Accelerator.MaxNumThreadsPerGroup ||
    tile > accelerator.Accelerator.MaxGroupSize.X || tile > accelerator.Accelerator.MaxGroupSize.Y ||
    sharedBytes > accelerator.Accelerator.MaxSharedMemoryPerGroup)
{
    Console.WriteLine($"Unsupported launch: device permits {accelerator.Accelerator.MaxNumThreadsPerGroup} " +
        $"threads and {accelerator.Accelerator.MaxSharedMemoryPerGroup} shared bytes per group.");
    return 2;
}

var naive = accelerator.Accelerator.LoadStreamKernel<ArrayView<float>, ArrayView<float>,
    ArrayView<float>, int>(Benchmark.Naive);
var tiled = accelerator.Accelerator.LoadStreamKernel<ArrayView<float>, ArrayView<float>,
    ArrayView<float>, int, SpecializedValue<int>>(MatMulTiled);
Console.WriteLine("csv,N,naive_ms,tiled_ms,speedup,naive_GFLOPS,tiled_GFLOPS,correct");

bool allCorrect = true;
int[] sizes = tile == defaultTile ? Benchmark.Sizes : [2048];
foreach (int n in sizes)
{
    using var data = new MatrixCase(accelerator.Accelerator, n);
    var (naiveMs, naiveCorrect) = data.Run(tile, naive);
    var (tiledMs, tiledCorrect) = data.Run(tile,
        (config, a, b, c, size) => tiled(config, a, b, c, size, new SpecializedValue<int>(tile)));
    bool correct = naiveCorrect && tiledCorrect;
    allCorrect &= correct;
    double speedup = naiveMs / tiledMs;
    double naiveRate = Benchmark.Gflops(n, naiveMs);
    double tiledRate = Benchmark.Gflops(n, tiledMs);
    Console.WriteLine(FormattableString.Invariant(
        $"csv,{n},{naiveMs:F3},{tiledMs:F3},{speedup:F2},{naiveRate:F1},{tiledRate:F1},{Benchmark.Result(correct)}"));
}
return allCorrect ? 0 : 1;

static void MatMulTiled(ArrayView<float> a, ArrayView<float> b, ArrayView<float> c,
    int n, SpecializedValue<int> tileSize)
{
    int tile = tileSize.Value;
    var tileA = SharedMemory.Allocate<float>(tile * tile);
    var tileB = SharedMemory.Allocate<float>(tile * tile);
    int tx = Group.IdxX;
    int ty = Group.IdxY;
    int row = Grid.IdxY * tile + ty;
    int col = Grid.IdxX * tile + tx;
    int slot = ty * tile + tx;
    float sum = 0;

    for (int offset = 0; offset < n; offset += tile)
    {
        int aCol = offset + tx;
        int bRow = offset + ty;
        tileA[slot] = row < n && aCol < n ? a[row * n + aCol] : 0f;
        tileB[slot] = bRow < n && col < n ? b[bRow * n + col] : 0f;
        Group.Barrier();

        for (int k = 0; k < tile; k++)
            sum += tileA[ty * tile + k] * tileB[k * tile + tx];

        Group.Barrier();
    }

    if (row < n && col < n)
        c[row * n + col] = sum;
}
