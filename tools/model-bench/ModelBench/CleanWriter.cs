using System.Text;

namespace ModelBench;

internal sealed class CleanWriter(TextWriter inner) : TextWriter
{
    public override Encoding Encoding => inner.Encoding;

    public static TextWriter Wrap(TextWriter inner) => new CleanWriter(inner);

    public override void Write(char value) => inner.Write(Printable.Clean(value.ToString()));

    public override void Write(char[] buffer, int index, int count) => Write(new string(buffer, index, count));

    public override void Write(string? value) => inner.Write(Printable.Clean(value ?? ""));

    public override void WriteLine(string? value) => inner.WriteLine(Printable.Clean(value ?? ""));

    public override Task WriteAsync(string? value) => inner.WriteAsync(Printable.Clean(value ?? ""));

    public override Task WriteLineAsync(string? value) => inner.WriteLineAsync(Printable.Clean(value ?? ""));

    public override void Flush() => inner.Flush();
}
