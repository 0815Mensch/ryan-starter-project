using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace ModelBench.Bubblewrap;

public static class SystemCallFilter
{
    private const ushort Load = 0x20;

    private const ushort JumpIfEqual = 0x15;

    private const ushort JumpIfAtLeast = 0x35;

    private const ushort Return = 0x06;

    private const uint CallNumber = 0;

    private const uint CallArchitecture = 4;

    private const uint FirstArgument = 16;

    private const uint Allow = 0x7fff_0000;

    private const uint RefuseWith = 0x0005_0000;

    private const uint NotPermitted = 1;

    private const uint NotImplemented = 38;

    private const uint AddressFamilyNotSupported = 97;

    private const uint FirstNumberOfOtherConvention = 0x4000_0000;

    private const uint IoUringSetup = 425;

    private const int StepLength = 8;

    private static readonly Dictionary<Architecture, CallNumbers> Numbers = new Dictionary<Architecture, CallNumbers>
    {
        [Architecture.X64] =
            new CallNumbers(Platform: 0xC000_003E, Keys: [248, 249, 250], Links: [88, 266], Socket: 41),
        [Architecture.Arm64] =
            new CallNumbers(Platform: 0xC000_00B7, Keys: [217, 218, 219], Links: [36], Socket: 198),
    };

    private enum AllowedSocket : uint
    {
        Unix = 1,
        InternetV4 = 2,
        InternetV6 = 10,
        Netlink = 16,
    }

    public static string FormatForPrintf(SymbolicLinks links)
    {
        Architecture architecture = RuntimeInformation.OSArchitecture;
        return Numbers.TryGetValue(architecture, out CallNumbers? numbers)
            ? string.Concat(ListSteps(numbers, links).SelectMany(ToBytes).Select(FormatOctal))
            : throw new InvalidOperationException($"--builds bwrap does not know the system calls of {architecture}.");
    }

    private static IEnumerable<Step> ListSteps(CallNumbers numbers, SymbolicLinks links) =>
    [
        new Step(Load, CallArchitecture),
        new Step(JumpIfEqual, numbers.Platform, StepsIfTrue: 1, StepsIfFalse: 0),
        new Step(Return, RefuseWith | NotPermitted),
        new Step(Load, CallNumber),
        new Step(JumpIfAtLeast, FirstNumberOfOtherConvention),
        new Step(Return, RefuseWith | NotPermitted),
        .. ListRefused(numbers, links).SelectMany(call => ReturnIfEqual(call, RefuseWith | NotPermitted)),
        .. ReturnIfEqual(IoUringSetup, RefuseWith | NotImplemented),
        new Step(JumpIfEqual, numbers.Socket, StepsIfTrue: 1, StepsIfFalse: 0),
        new Step(Return, Allow),
        new Step(Load, FirstArgument),
        .. Enum.GetValues<AllowedSocket>().SelectMany(family => ReturnIfEqual((uint)family, Allow)),
        new Step(Return, RefuseWith | AddressFamilyNotSupported),
    ];

    private static IEnumerable<uint> ListRefused(CallNumbers numbers, SymbolicLinks links) =>
        links == SymbolicLinks.Refused ? numbers.Keys.Concat(numbers.Links) : numbers.Keys;

    private static Step[] ReturnIfEqual(uint value, uint answer) =>
        [new Step(JumpIfEqual, value), new Step(Return, answer)];

    private static byte[] ToBytes(Step step)
    {
        byte[] bytes = new byte[StepLength];
        BinaryPrimitives.WriteUInt16LittleEndian(bytes, step.Code);
        bytes[2] = step.StepsIfTrue;
        bytes[3] = step.StepsIfFalse;
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(start: 4), step.Value);
        return bytes;
    }

    private static string FormatOctal(byte value) =>
        "\\" + Convert.ToString(value, toBase: 8).PadLeft(totalWidth: 3, '0');

    private sealed record CallNumbers(
        uint Platform,
        IReadOnlyList<uint> Keys,
        IReadOnlyList<uint> Links,
        uint Socket);

    private sealed record Step(ushort Code, uint Value, byte StepsIfTrue = 0, byte StepsIfFalse = 1);
}
