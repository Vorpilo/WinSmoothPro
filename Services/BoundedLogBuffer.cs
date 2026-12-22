using System;
using System.Collections.Generic;

namespace WinSmoothPro.Services;

public sealed class BoundedLogBuffer
{
    private readonly int _maxLines;
    private readonly Queue<string> _lines;

    public BoundedLogBuffer(int maxLines = 500)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxLines);
        _maxLines = maxLines;
        _lines = new Queue<string>(Math.Min(maxLines, 64));
    }

    public int Count => _lines.Count;

    public void AppendLine(string line)
    {
        if (_lines.Count >= _maxLines)
        {
            _lines.Dequeue();
        }
        _lines.Enqueue(line);
    }

    public void Clear() => _lines.Clear();

    public override string ToString() => string.Join(Environment.NewLine, _lines);
}
