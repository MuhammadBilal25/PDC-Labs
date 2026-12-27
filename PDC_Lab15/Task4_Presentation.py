"""Build the tuning chart and seven-slide PDF from the measured Lab 15 results."""

import csv
from pathlib import Path
from statistics import median

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.backends.backend_pdf import PdfPages

LAB = Path(__file__).resolve().parent
OUTPUT = LAB / "Output"
INK = "#14233D"
BLUE = "#2764A5"
SLATE = "#5B697B"


def runs(filename):
    with (OUTPUT / filename).open(encoding="utf-8-sig", newline="") as file:
        file.readline()
        return list(csv.DictReader(file))


def timing_chart(axis, labels, times):
    bars = axis.bar(labels, times, color=[SLATE, BLUE], width=0.52)
    axis.bar_label(bars, labels=[f"{time:,.0f} ms" for time in times], padding=6, fontsize=13)
    axis.set_ylabel("Median measured time (ms)", fontsize=12)
    axis.set_ylim(0, max(times) * 1.2)
    axis.spines[["top", "right"]].set_visible(False)
    axis.tick_params(labelsize=12)


def slide(title, subtitle, items=()):
    figure = plt.figure(figsize=(13.333, 7.5), facecolor="#F6F8FB")
    figure.text(0.075, 0.91, "CS426L   /   LAB 15", color=BLUE, fontsize=14, weight="bold")
    figure.text(0.075, 0.80, title, color=INK, fontsize=31, weight="bold")
    figure.text(0.075, 0.72, subtitle, color=SLATE, fontsize=16)
    for index, (heading, detail) in enumerate(items):
        y = 0.58 - 0.16 * index
        figure.text(0.075, y, heading, color=BLUE, fontsize=18, weight="bold")
        figure.text(0.075, y - 0.06, detail, color=INK, fontsize=15)
    return figure


def main():
    baseline = runs("Task1_Baseline.csv")
    optimized = runs("Task2_Optimized.csv")
    labels = ["Baseline", "Loop interchange"]
    times = [median(float(row["total_ms"]) for row in group) for group in (baseline, optimized)]
    shares = [
        100 * sum(float(row["multiply_ms"]) / float(row["total_ms"]) for row in group) / len(group)
        for group in (baseline, optimized)
    ]
    with (OUTPUT / "Task2_Prediction.csv").open(encoding="utf-8-sig") as file:
        predicted = float(next(csv.DictReader(file))["predicted_total_speedup"])
    with (OUTPUT / "tuning.csv").open("w", newline="", encoding="utf-8") as file:
        writer = csv.writer(file)
        writer.writerow(["version", "time_ms"])
        writer.writerows(zip(labels, times))

    figure, axis = plt.subplots(figsize=(7.5, 4.2), layout="constrained")
    timing_chart(axis, labels, times)
    figure.savefig(OUTPUT / "tuning.png", dpi=180)
    plt.close(figure)

    profile, axis = plt.subplots(figsize=(8.5, 2.7), layout="constrained")
    axis.barh(labels, shares, color=BLUE, label="Multiply")
    axis.barh(labels, [100 - share for share in shares], left=shares, color="#BAC3CE", label="Other phases")
    for index, share in enumerate(shares):
        axis.text(52, index, f"{share:.2f}%", ha="center", va="center", color="white", fontsize=13)
    axis.invert_yaxis()
    axis.set_xlim(0, 100)
    axis.set_xlabel("Mean share of measured run time (%)")
    axis.legend(loc="upper center", bbox_to_anchor=(0.5, -0.20), ncol=2, frameon=False)
    axis.spines[["top", "right", "left"]].set_visible(False)
    profile.savefig(OUTPUT / "phase_profile.png", dpi=180)
    plt.close(profile)

    slides = [
        slide("Tuning matrix multiplication", "Intel Core i5-8400H on DESKTOP-JJ8CUMQ",
              [("One change", "Reorder the loops to walk matrix rows sequentially."),
               ("Measured result", f"{times[0] / times[1]:.2f}× faster by median total time.")]),
        slide("The benchmark held the workload fixed", "C# on .NET 8, Release build",
              [("Workload", "Single-threaded multiplication of two 1,024 × 1,024 float matrices."),
               ("Measurement", "Five timed runs per version after warm-up. Stopwatch recorded five phases."),
               ("Correctness", "Fixed input seeds, checksum, and an element-by-element comparison.")]),
        slide("Multiplication dominated both profiles", "Stopwatch instrumentation across five runs per version"),
        slide("Loop interchange gives sequential access", "Same arithmetic and accumulation order for each output cell",
              [("Baseline order   i → j → k", "The inner loop walks down a column of B, jumping 4,096 bytes."),
               ("Tuned order   i → k → j", "The inner loop streams across rows of B and C."),
               ("Result check", "Maximum absolute difference was 0. The SHA-256 fingerprints matched.")]),
        slide(f"Median run time fell by {times[0] / times[1]:.2f}×",
              f"Amdahl estimate {predicted:.2f}× using a 4× assumed local speedup"),
        slide("Earlier labs exposed different scaling limits", "Examples from the saved semester measurements",
              [("Lab 12   Serial work and overhead", "Strong-scaling speedup peaked at 3.66× with 8 workers."),
               ("Lab 11   Load imbalance", "Dynamic scheduling reduced Mandelbrot time from 298.1 to 153.6 ms."),
               ("Lab 10   Collective overhead", "The small array-sum test took 3 ms at 1 rank and 93 ms at 8 ranks.")]),
        slide("The multiplication kernel is still the hotspot", "The profile identifies the next place to measure",
              [("Remaining work", f"The tuned kernel consumed {shares[1]:.2f}% of measured time."),
               ("Evidence to collect next", "Use cache and bandwidth counters before choosing blocking or vectorization."),
               ("What transfers", "Confirm correctness and measure the whole workload again after each change.")]),
    ]
    for index, filename in [(2, "phase_profile.png"), (4, "tuning.png")]:
        chart_axis = slides[index].add_axes([0.08, 0.105, 0.84, 0.56])
        chart_axis.imshow(plt.imread(OUTPUT / filename))
        chart_axis.axis("off")

    with PdfPages(LAB / "Lab 15 Presentation.pdf") as pdf:
        for figure in slides:
            pdf.savefig(figure)
            plt.close(figure)

    print(f"Generated seven slides. Median speedup: {times[0] / times[1]:.3f}x.")


if __name__ == "__main__":
    main()
