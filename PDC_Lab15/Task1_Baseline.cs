using System.Runtime.CompilerServices;

static class Task1Baseline
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Multiply(float[] a, float[] b, float[] c, int size)
    {
        for (int i = 0; i < size; i++)
        {
            int row = i * size;
            for (int j = 0; j < size; j++)
            {
                float sum = 0;
                for (int k = 0; k < size; k++)
                    sum += a[row + k] * b[k * size + j];

                c[row + j] = sum;
            }
        }
    }
}
