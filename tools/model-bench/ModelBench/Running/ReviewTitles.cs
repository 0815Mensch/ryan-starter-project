namespace ModelBench.Running;

internal sealed class ReviewTitles
{
    private ReviewTitle? _heading;

    private ReviewTitle? _item;

    private ReviewTitle? _itemInDiff;

    public void Add(ReviewLine line, int unreadBefore)
    {
        AddFollower(line);
        _itemInDiff = line.Kind is LineKind.Fence or LineKind.Heading ? null : _itemInDiff;
        if (line.Kind == LineKind.Heading)
        {
            _heading = new ReviewTitle(line, unreadBefore, []);
            _item = null;
        }
        else if (line.Kind == LineKind.Item && !line.SaysNothing)
        {
            _item = new ReviewTitle(line, unreadBefore, []);
        }
    }

    public void AddDiffText(ReviewLine line, int unreadBefore)
    {
        AddFollower(line);
        _itemInDiff = line.Kind == LineKind.Item ? new ReviewTitle(line, unreadBefore, []) : _itemInDiff;
    }

    public ReviewTitle? TakeFor(ReviewLine severity)
    {
        ReviewTitle? itemAbove = Array.Find([_itemInDiff, _item], item => item?.Line.Indent < severity.Indent);
        ReviewTitle? title = itemAbove ?? _heading ?? _item;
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

internal sealed record ReviewTitle(ReviewLine Line, int UnreadBefore, List<string> Followers);
