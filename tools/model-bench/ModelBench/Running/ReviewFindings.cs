namespace ModelBench.Running;

public static class ReviewFindings
{
    public static IReadOnlyList<Finding> Read(string text)
    {
        FindingCollector collector = new FindingCollector();
        foreach (string line in text.ReplaceLineEndings("\n").Split('\n'))
        {
            collector.Add(ReviewLine.Read(line));
        }

        return collector.Finish();
    }

    public static bool HasMinor(string text) => Read(text).Any(found => found.Severity == Severity.Minor);

    private sealed class FindingCollector
    {
        private readonly List<Finding> _findings = [];

        private OpenFinding? _open;

        private Section? _section;

        public void Add(ReviewLine line)
        {
            if (_open?.TryContinue(line) == true)
            {
                return;
            }

            Close();
            switch (line.Kind)
            {
                case LineKind.Finding:
                    _section = null;
                    Open(line.Severity, line);
                    break;
                case LineKind.Label:
                    _section = Section.Under(line);
                    break;
                case LineKind.Item:
                    AddItem(line);
                    break;
                case LineKind.Boundary or LineKind.Heading:
                    _section = null;
                    break;
                case LineKind.Plain or LineKind.Fence or LineKind.TableRow:
                    LeaveFilledSection(line);
                    break;
            }
        }

        public List<Finding> Finish()
        {
            Close();
            return _findings;
        }

        private void AddItem(ReviewLine line)
        {
            if (_section is null || line.Indent < _section.MinIndent)
            {
                _section = null;
                return;
            }

            _section = _section with { HasItem = true };
            Open(_section.Severity, line);
        }

        private void LeaveFilledSection(ReviewLine line)
        {
            if (_section is { HasItem: true } && line.Indent == 0)
            {
                _section = null;
            }
        }

        private void Open(Severity severity, ReviewLine line)
        {
            if (!line.SaysNothing)
            {
                _open = new OpenFinding(severity, line);
            }
        }

        private void Close()
        {
            if (_open is not null)
            {
                _findings.Add(_open.ToFinding());
                _open = null;
            }
        }
    }

    private sealed class OpenFinding(Severity severity, ReviewLine start)
    {
        private readonly List<string> _lines = [start.Found];

        public bool TryContinue(ReviewLine line)
        {
            bool isContinued = IsContinuedBy(line);
            if (isContinued)
            {
                _lines.Add(line.Raw);
            }

            return isContinued;
        }

        public Finding ToFinding() => new Finding(severity, string.Join('\n', _lines).TrimEnd());

        private bool IsContinuedBy(ReviewLine line) => line.Kind switch
        {
            LineKind.Finding or LineKind.Label or LineKind.Boundary => false,
            _ when start.IsTableRow => false,
            _ when start.IsHeading => line.Kind != LineKind.Heading,
            LineKind.Blank => true,
            _ when line.Indent > start.Indent => true,
            LineKind.Plain => !string.IsNullOrWhiteSpace(_lines[^1]),
            _ => false,
        };
    }

    private sealed record Section(Severity Severity, int MinIndent)
    {
        public bool HasItem { get; init; }

        public static Section Under(ReviewLine label) =>
            new Section(label.Severity, label.IsListItem ? label.Indent + 1 : 0);
    }
}

public sealed record Finding(Severity Severity, string Text);

public enum Severity
{
    Critical,
    Important,
    Minor,
}
