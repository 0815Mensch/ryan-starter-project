namespace ModelBench.Running;

public static class ReviewFindings
{
    public static IReadOnlyList<Finding> Read(string text) => Collect(text).Findings;

    public static IReadOnlyList<string> ListUnread(string text) => Collect(text).Unread;

    public static bool HasMinorOrUnread(string text)
    {
        Collected collected = Collect(text);
        return collected.Unread.Count > 0 || collected.Findings.Any(found => found.Severity == Severity.Minor);
    }

    private static Collected Collect(string text)
    {
        FindingCollector collector = new FindingCollector();
        foreach (string line in text.ReplaceLineEndings("\n").Split('\n'))
        {
            collector.Add(ReviewLine.Read(line));
        }

        return collector.Finish();
    }

    private sealed record Collected(IReadOnlyList<Finding> Findings, IReadOnlyList<string> Unread);

    private sealed class FindingCollector
    {
        private readonly List<Finding> _findings = [];

        private readonly UnreadLines _unread = new UnreadLines();

        private readonly Titles _titles = new Titles();

        private OpenFinding? _open;

        private Section? _section;

        private AnswerPart _part;

        private bool _isInDiff;

        public void Add(ReviewLine read)
        {
            _isInDiff = read.Kind == LineKind.Fence ? read.StartsDiff : _isInDiff;
            ReviewLine line = _part == AnswerPart.Other ? read.WithoutLooseForm() : read;
            if (_open?.TryContinue(line) != true)
            {
                Close();
                EnterPart(line);
                AddToPart(line);
            }
        }

        public Collected Finish()
        {
            Close();
            return new Collected(_findings, _unread.Lines);
        }

        private void AddToPart(ReviewLine line)
        {
            switch (line.Kind)
            {
                case LineKind.Finding:
                    _section = null;
                    Open(line.Severity, line, line.Indent);
                    break;
                case LineKind.Severity:
                    AddSeverity(line);
                    break;
                case LineKind.Label:
                    _section = Section.Under(line, _unread.Count);
                    break;
                case LineKind.Item:
                    AddItem(line);
                    break;
                case LineKind.Boundary or LineKind.Heading:
                    _section = null;
                    LeaveUnread(line);
                    break;
                default:
                    AddText(line);
                    break;
            }
        }

        private void EnterPart(ReviewLine line)
        {
            if (line.Part != AnswerPart.None)
            {
                _part = line.Part;
                _titles.Clear();
            }
            else if (_part == AnswerPart.Other && line.Kind is LineKind.Heading or LineKind.Label)
            {
                _part = AnswerPart.None;
            }
        }

        private void AddSeverity(ReviewLine line)
        {
            Title? title = _titles.TakeFor(line);
            _section = title is null ? Section.Under(line, _unread.Count) : null;
            if (title is not null)
            {
                _unread.ForgetFrom(title.UnreadBefore);
                _open = new OpenFinding(line.Severity, title.Line, title.Followers);
            }
        }

        private void AddItem(ReviewLine line)
        {
            if (IsDiffText(line))
            {
                LeaveUnread(line);
                return;
            }

            if (_section is null || line.Indent < _section.MinIndent)
            {
                _section = null;
                LeaveUnread(line);
                return;
            }

            OpenInSection(_section, line);
        }

        private void AddText(ReviewLine line)
        {
            if (_section is not null && _section.Takes(line))
            {
                OpenInSection(_section, line);
                return;
            }

            if (_section is { HasItem: true } && line.Kind != LineKind.Blank && line.Indent == 0)
            {
                _section = null;
            }

            LeaveUnread(line);
        }

        private void OpenInSection(Section section, ReviewLine line)
        {
            _unread.ForgetFrom(section.UnreadBefore);
            _section = section with { HasItem = true };
            int proseIndent = Math.Min(line.Indent, section.ProseIndent - 1);
            Open(section.Severity, line, line.Kind == LineKind.Item ? line.Indent : proseIndent);
            _open?.TakeFieldsFrom(section.ProseIndent - 1);
        }

        private void LeaveUnread(ReviewLine line)
        {
            bool isInRow = _part != AnswerPart.Other && line.Kind is LineKind.Item or LineKind.TableRow;
            if (IsDiffText(line))
            {
                bool isLikely = _section is not null || line.StartsWithPlace || line.HasSeverityAndPlace;
                LeaveDiffTextUnread(line, isInRow && isLikely);
                return;
            }

            _titles.Add(line, _unread.Count);
            bool isUnderSeverity = _section is { HasItem: false } && line.Kind == LineKind.Plain;
            bool isExpected = _part == AnswerPart.Findings || isUnderSeverity;
            _unread.Add(line, isExpected || (isInRow && line.HasSeverityAndPlace));
        }

        private bool IsDiffText(ReviewLine line) => _isInDiff && line.LooksLikeDiffText;

        private void LeaveDiffTextUnread(ReviewLine line, bool isLikely)
        {
            int unreadBefore = _unread.Count;
            _unread.Add(line, isLikely);
            if (isLikely)
            {
                _titles.Clear();
                _section = _section is null ? null : _section with { UnreadBefore = _unread.Count };
            }

            _titles.AddDiffText(line, unreadBefore);
        }

        private void Open(Severity severity, ReviewLine line, int indent)
        {
            _unread.ForgetHeading();
            _titles.Clear();
            if (!line.SaysNothing)
            {
                _open = new OpenFinding(severity, line, []) { Indent = indent };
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

    private sealed class UnreadLines
    {
        private readonly List<ReviewLine> _lines = [];

        private bool _isGoingOn;

        public int Count => _lines.Count;

        public IReadOnlyList<string> Lines => [.. _lines.Select(line => line.Raw.Trim())];

        public void Add(ReviewLine line, bool isExpected)
        {
            bool isTableRule = line.Kind == LineKind.TableRow && !line.HasText;
            if (isTableRule && _lines is [.., { Kind: LineKind.TableRow }])
            {
                ForgetFrom(Count - 1);
            }

            bool isUnread = isExpected && line.CanBeAFinding;
            bool isContinued = _isGoingOn && line.Kind == LineKind.Plain;
            if (isUnread && !isContinued)
            {
                _lines.Add(line);
            }

            _isGoingOn = isUnread;
        }

        public void ForgetHeading()
        {
            if (_lines is [.., { Kind: LineKind.Heading }])
            {
                ForgetFrom(Count - 1);
            }
        }

        public void ForgetFrom(int index) => _lines.RemoveRange(Math.Min(index, Count), Math.Max(0, Count - index));
    }

    private sealed class Titles
    {
        private Title? _heading;

        private Title? _item;

        private Title? _itemInDiff;

        public void Add(ReviewLine line, int unreadBefore)
        {
            AddFollower(line);
            _itemInDiff = line.Kind is LineKind.Fence or LineKind.Heading ? null : _itemInDiff;
            if (line.Kind == LineKind.Heading)
            {
                _heading = new Title(line, unreadBefore, []);
                _item = null;
            }
            else if (line.Kind == LineKind.Item && !line.SaysNothing)
            {
                _item = new Title(line, unreadBefore, []);
            }
        }

        public void AddDiffText(ReviewLine line, int unreadBefore)
        {
            AddFollower(line);
            _itemInDiff = line.Kind == LineKind.Item ? new Title(line, unreadBefore, []) : _itemInDiff;
        }

        public Title? TakeFor(ReviewLine severity)
        {
            Title? itemAbove = Array.Find([_itemInDiff, _item], item => item?.Line.Indent < severity.Indent);
            Title? title = itemAbove ?? _heading ?? _item;
            Clear();
            return title;
        }

        public void Clear() => (_heading, _item, _itemInDiff) = (null, null, null);

        private void AddFollower(ReviewLine line)
        {
            _heading?.Followers.Add(line.Raw);
            _item?.Followers.Add(line.Raw);
            _itemInDiff?.Followers.Add(line.Raw);
        }
    }

    private sealed record Title(ReviewLine Line, int UnreadBefore, List<string> Followers);

    private sealed class OpenFinding(Severity severity, ReviewLine start, IReadOnlyList<string> followers)
    {
        private readonly List<string> _lines = [start.Found, .. followers];

        private int _fieldIndent = int.MaxValue;

        public int Indent { get; init; } = start.Indent;

        public void TakeFieldsFrom(int indent) => _fieldIndent = indent;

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
            _ when line.Indent > Indent => true,
            LineKind.Item when line.IsField => line.Indent >= _fieldIndent,
            LineKind.Plain => !string.IsNullOrWhiteSpace(_lines[^1]),
            _ => false,
        };
    }

    private sealed record Section(Severity Severity, int MinIndent, int UnreadBefore)
    {
        public bool HasItem { get; init; }

        public int ProseIndent { get; init; } = int.MaxValue;

        public bool Takes(ReviewLine line) =>
            line.Kind == LineKind.Plain && (line.StartsWithPlace || line.Indent >= ProseIndent);

        public static Section Under(ReviewLine label, int unreadBefore)
        {
            int deeper = label.Indent + 1;
            return (label.Kind, label.IsListItem) switch
            {
                (LineKind.Severity, true) =>
                    new Section(label.Severity, MinIndent: 0, unreadBefore) { ProseIndent = deeper },
                (LineKind.Label, true) => new Section(label.Severity, MinIndent: deeper, unreadBefore),
                _ => new Section(label.Severity, MinIndent: 0, unreadBefore),
            };
        }
    }
}

public sealed record Finding(Severity Severity, string Text);

public enum Severity
{
    Critical,
    Important,
    Minor,
}
