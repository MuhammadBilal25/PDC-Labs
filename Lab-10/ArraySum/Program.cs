
using System;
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

            int totalSize = 100000;
            int chunkSize = (totalSize + size - 1) / size;
            int paddedSize = chunkSize * size;

            int[][] chunks = null;
            int[] numbers = null;

            if (rank == 0)
            {
                numbers = new int[paddedSize];

                for (int i = 0; i < totalSize; i++)
                    numbers[i] = i + 1;

                chunks = new int[size][];

                for (int p = 0; p < size; p++)
                {
                    chunks[p] = new int[chunkSize];

                    for (int j = 0; j < chunkSize; j++)
                        chunks[p][j] = numbers[p * chunkSize + j];
                }
            }

            world.Barrier();
            var watch = System.Diagnostics.Stopwatch.StartNew();

            int[] localNumbers = world.Scatter(chunks, 0);

            int localSum = 0;
            int localMax = 0;

            foreach (int value in localNumbers)
            {
                localSum += value;

                if (value > localMax)
                    localMax = value;
            }

            int globalSum = world.Reduce(
                localSum, Operation<int>.Add, 0);

            int globalMax = world.Reduce(
                localMax, Operation<int>.Max, 0);

            world.Barrier();
            watch.Stop();

            if (rank == 0)
            {
                int expectedSum = 0;
                int expectedMax = 0;

                for (int i = 0; i < totalSize; i++)
                {
                    expectedSum += i + 1;
                    expectedMax = i + 1;
                }

                Console.WriteLine("MPI DISTRIBUTED ARRAY SUM");
                Console.WriteLine("-------------------------");
                Console.WriteLine("Ranks: " + size);
                Console.WriteLine("Total elements: " + totalSize);
                Console.WriteLine("Chunk size: " + chunkSize);
                Console.WriteLine("Padding: " + (paddedSize - totalSize));
                Console.WriteLine("Distributed Sum: " + globalSum);
                Console.WriteLine("Sequential Sum: " + expectedSum);
                Console.WriteLine("Distributed Max: " + globalMax);
                Console.WriteLine("Sequential Max: " + expectedMax);

                Console.WriteLine("Sum correct: " +
                    (globalSum == expectedSum ? "YES" : "NO"));

                Console.WriteLine("Max correct: " +
                    (globalMax == expectedMax ? "YES" : "NO"));

                Console.WriteLine("Time: " + watch.ElapsedMilliseconds + " ms");
            }
        }
    }
}
