using System.Globalization;

const uint magic = 0x43504b54;
const string checkpoint = "state.ckpt";
const string temporary = "state.tmp";

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
long total = 200_000_000;
long every = 20_000_000;
int pauseMs = 0;
if (args.Length > 3 ||
    (args.Length > 0 && !long.TryParse(args[0], out total)) ||
    (args.Length > 1 && !long.TryParse(args[1], out every)) ||
    (args.Length > 2 && !int.TryParse(args[2], out pauseMs)) ||
    total <= 0 || every <= 0 || pauseMs < 0)
{
    Console.Error.WriteLine("Usage: Task5 [total > 0] [checkpoint interval > 0] [pause ms >= 0]");
    return 1;
}

long start = 0;
double sum = 0;
if (File.Exists(checkpoint))
{
    if (TryLoad(out start, out sum))
        Console.WriteLine($"resuming from iteration {start}");
    else
        Console.WriteLine("invalid checkpoint; restarting from iteration 0");
}
else
{
    Console.WriteLine("starting from iteration 0");
}

for (long i = start; i < total; i++)
{
    sum += Math.Sin(i * 1.0e-6) / (1.0 + (i % 7));
    long completed = i + 1;
    if (completed % every == 0 && completed < total)
    {
        Save(completed, sum);
        Console.WriteLine($"checkpoint at iteration {completed}");
        if (pauseMs > 0)
            Thread.Sleep(pauseMs);
    }
}

Console.WriteLine($"done: iterations={total} result={sum:F12}");
Console.WriteLine($"result bits: 0x{BitConverter.DoubleToInt64Bits(sum):X16}");
File.Delete(checkpoint);
return 0;

bool TryLoad(out long iteration, out double value)
{
    iteration = 0;
    value = 0;
    try
    {
        using var reader = new BinaryReader(File.OpenRead(checkpoint));
        uint header = reader.ReadUInt32();
        long savedTotal = reader.ReadInt64();
        long completed = reader.ReadInt64();
        double aggregate = reader.ReadDouble();
        uint checksum = reader.ReadUInt32();
        if (header != magic || savedTotal != total || completed <= 0 || completed >= total ||
            !double.IsFinite(aggregate) || checksum != Checksum(savedTotal, completed, aggregate) ||
            reader.BaseStream.Position != reader.BaseStream.Length)
            return false;

        iteration = completed;
        value = aggregate;
        return true;
    }
    catch (IOException)
    {
        return false;
    }
}

void Save(long completed, double value)
{
    using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
    using (var writer = new BinaryWriter(stream))
    {
        writer.Write(magic);
        writer.Write(total);
        writer.Write(completed);
        writer.Write(value);
        writer.Write(Checksum(total, completed, value));
        writer.Flush();
        stream.Flush(flushToDisk: true);
    }
    File.Move(temporary, checkpoint, overwrite: true);
}

static uint Checksum(long total, long iteration, double value)
{
    uint hash = 2166136261;
    foreach (byte b in BitConverter.GetBytes(total))
        hash = unchecked((hash ^ b) * 16777619);
    foreach (byte b in BitConverter.GetBytes(iteration))
        hash = unchecked((hash ^ b) * 16777619);
    foreach (byte b in BitConverter.GetBytes(value))
        hash = unchecked((hash ^ b) * 16777619);
    return hash;
}
