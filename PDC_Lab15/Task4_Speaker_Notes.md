# Lab 15 speaker notes

## 1. Tuning matrix multiplication · 35 s

Introduce the question: how much performance can we recover by changing loop order on the same CPU? Name the Intel Core i5-8400H, the machine, and the single-threaded C# workload. Preview the 2.92× median improvement.

## 2. Benchmark design · 50 s

Explain the fixed 1,024 × 1,024 matrices and why the Release build and warm-up matter. Describe the five repeats and the two reported time scopes. Total measured time spans allocation through checksum, and the kernel time covers only multiplication. Hashing and console output are outside the timer.

## 3. Profile evidence · 55 s

Point to the baseline bar and identify multiplication's 99.61% average time share. Explain that this is an instrumented phase profile. Use the second bar to show that multiplication still dominates after tuning. The chart records time shares and cannot establish a hardware cache-miss rate.

## 4. Loop interchange · 60 s

Walk through one iteration of the old inner loop. The row-major array stores adjacent columns beside each other, so changing rows jumps 4,096 bytes. In the tuned version j is innermost, so both B and C are accessed sequentially. Each output still accumulates products in the same k order. Mention the identical SHA-256 and zero maximum absolute error.

## 5. Measured speedup · 60 s

Compare the median times of 3,945.01 and 1,350.69 ms. Explain that the 3.95× Amdahl forecast assumed a 4× local improvement. The observed local improvement was closer to 3×. The forecast was sensitive to that assumption because the kernel was almost the entire baseline.

## 6. Semester evidence · 60 s

Contrast the mechanisms in the three experiments. Lab 12 shows the loss in efficiency at larger worker counts. Lab 11 shows why dynamic scheduling helps when rows have unequal costs. Lab 10 shows how overhead can dominate a short MPI workload. Relate each example to the measurement used to identify it.

## 7. Conclusion and next test · 40 s

Close with the verified speedup and mention that multiplication remains the first place to investigate. Hardware performance counters would help distinguish memory stalls from instruction throughput. Any further tuning should repeat the fingerprint and timing checks.

**Planned total: 360 seconds (6 minutes).**
