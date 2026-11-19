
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

            int n = size - 1;

            if (n < 1)
            {
                if (rank == 0)
                    Console.WriteLine("Use at least 2 MPI ranks.");
                return;
            }

            int w = args.Length > 0 ? int.Parse(args[0]) : 3;
            int r = args.Length > 1 ? int.Parse(args[1]) : 3;

            if (w < 1 || w > n || r < 1 || r > n)
            {
                if (rank == 0)
                    Console.WriteLine("W and R must be between 1 and N.");
                return;
            }

            int localVersion = 0;
            int fresh = 0;
            int stale = 0;

            Random random = new Random(100);

            for (int trial = 1; trial <= 300; trial++)
            {
                int[] writeMask = null;
                int[] readMask = null;

                if (rank == 0)
                {
                    writeMask = new int[n];
                    readMask = new int[n];

                    int[] order = new int[n];

                    for (int i = 0; i < n; i++)
                        order[i] = i;

                    // Select W replicas for the write
                    for (int i = n - 1; i > 0; i--)
                    {
                        int j = random.Next(i + 1);
                        int temp = order[i];
                        order[i] = order[j];
                        order[j] = temp;
                    }

                    for (int i = 0; i < w; i++)
                        writeMask[order[i]] = 1;

                    // Select R replicas for the read
                    for (int i = n - 1; i > 0; i--)
                    {
                        int j = random.Next(i + 1);
                        int temp = order[i];
                        order[i] = order[j];
                        order[j] = temp;
                    }

                    for (int i = 0; i < r; i++)
                        readMask[order[i]] = 1;
                }

                world.Broadcast(ref writeMask, 0);

                // Write the latest version to selected replicas
                if (rank > 0 && writeMask[rank - 1] == 1)
                    localVersion = trial;

                world.Broadcast(ref readMask, 0);

                // Every rank sends its local version to root
                int[] versions = world.Gather(localVersion, 0);

                if (rank == 0)
                {
                    int newestVersion = 0;

                    for (int i = 0; i < n; i++)
                    {
                        if (readMask[i] == 1 &&
                            versions[i + 1] > newestVersion)
                        {
                            newestVersion = versions[i + 1];
                        }
                    }

                    if (newestVersion == trial)
                        fresh++;
                    else
                        stale++;
                }
            }

            if (rank == 0)
            {
                Console.WriteLine("QUORUM REPLICATION");
                Console.WriteLine("------------------");
                Console.WriteLine("Replicas N: " + n);
                Console.WriteLine("Write quorum W: " + w);
                Console.WriteLine("Read quorum R: " + r);
                Console.WriteLine("W + R: " + (w + r));

                Console.WriteLine("W + R > N: " +
                    (w + r > n ? "YES" : "NO"));

                Console.WriteLine("Fresh reads: " + fresh);
                Console.WriteLine("Stale reads: " + stale);

                Console.WriteLine("Guarantee holds: " +
                    (w + r > n && stale == 0 ? "YES" : "NO"));
            }
        }
    }
}
