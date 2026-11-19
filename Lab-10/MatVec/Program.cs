
using System;
using System.Diagnostics;
using MPI;

class Program
{
    static void Main(string[] args)
    {
        using (new MPI.Environment(ref args))
        {
            Intracommunicator world = Communicator.world;

            int rank = world.Rank;
            int size = world.Size;

            int n = 2048;
            int rowsPerRank = (n + size - 1) / size;
            int paddedRows = rowsPerRank * size;

            double[]? x = null;
            double[][]? rowBlocks = null;

            if (rank == 0)
            {
                x = new double[n];

                for (int j = 0; j < n; j++)
                    x[j] = 1.0;

                rowBlocks = new double[size][];

                for (int p = 0; p < size; p++)
                {
                    rowBlocks[p] = new double[rowsPerRank * n];

                    for (int i = 0; i < rowsPerRank; i++)
                    {
                        int globalRow = p * rowsPerRank + i;

                        for (int j = 0; j < n; j++)
                        {
                            if (globalRow < n)
                                rowBlocks[p][i * n + j] =
                                    globalRow + j + 1;
                        }
                    }
                }
            }

            world.Barrier();
            Stopwatch watch = Stopwatch.StartNew();

            world.Broadcast(ref x, 0);

            double[] localRows = new double[rowsPerRank * n];
            localRows = world.Scatter(rowBlocks, 0);

            double[] localY = new double[rowsPerRank];

            for (int i = 0; i < rowsPerRank; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    localY[i] += localRows[i * n + j] * x![j];
                }
            }

            double[][] allResults = world.Gather(localY, 0);

            world.Barrier();
            watch.Stop();

            if (rank == 0)
            {
                double[] result = new double[n];

                for (int p = 0; p < size; p++)
                {
                    for (int i = 0; i < rowsPerRank; i++)
                    {
                        int globalRow = p * rowsPerRank + i;

                        if (globalRow < n)
                            result[globalRow] = allResults[p][i];
                    }
                }

                bool correct = true;

                for (int i = 0; i < n; i++)
                {
                    double expected = 0;

                    for (int j = 0; j < n; j++)
                        expected += (i + j + 1) * 1.0;

                    if (Math.Abs(result[i] - expected) > 0.000001)
                        correct = false;
                }

                Console.WriteLine("DISTRIBUTED MATRIX VECTOR");
                Console.WriteLine("-------------------------");
                Console.WriteLine("Matrix size: " + n + " x " + n);
                Console.WriteLine("Ranks: " + size);
                Console.WriteLine("Rows per rank: " + rowsPerRank);
                Console.WriteLine("Correct: " + (correct ? "YES" : "NO"));
                Console.WriteLine("Total time: " +
                    watch.Elapsed.TotalMilliseconds.ToString("F3") + " ms");

                Console.WriteLine("First result: " + result[0]);
                Console.WriteLine("Last result: " + result[n - 1]);
            }
        }
    }
}
