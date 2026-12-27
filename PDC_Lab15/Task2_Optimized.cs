using System.Runtime.CompilerServices;

static class Task2Optimized
{
    // The output starts at zero. Each cell still accumulates factors in k order.
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Multiply(float[] a, float[] b, float[] c, int size)
    {
        for (int i = 0; i < size; i++)
        {
            int row = i * size;
            for (int k = 0; k < size; k++)
            {
                float factor = a[row + k];
                int bRow = k * size;
                for (int j = 0; j < size; j++)
                    c[row + j] += factor * b[bRow + j];
            }
        }
    }
}
