using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace ZSshManager;

/// <summary>
/// A small VT-style terminal screen model for common interactive SSH applications.
/// Supports cursor addressing/movement, erase/insert/delete operations, scrolling,
/// saved cursor state, and ANSI SGR colors. It is not a complete xterm implementation.
/// </summary>
internal sealed class AnsiTerminalRenderer
{
    private const int DefaultColumns = 120;
    private const int DefaultRows = 35;
    private const int MaxScrollbackRows = 1500;
    private readonly RichTextBox view;
    private readonly StringBuilder escape = new();
    private readonly List<List<Cell>> lines = new();
    private int cursorRow;
    private int cursorColumn;
    private int savedRow;
    private int savedColumn;
    private int columns = DefaultColumns;
    private int rows = DefaultRows;
    private Brush foreground = BrushFromRgb(232, 226, 243);
    private Brush background = BrushFromRgb(16, 15, 22);
    private bool bold;
    private bool inEscape;
    private bool inCsi;
    private bool inStringControl;
    private bool stringControlEscape;
    private bool alternateScreen;
    private bool bracketedPaste;
    private ScreenState? primaryScreen;

    private sealed record ScreenState(
        List<List<Cell>> Lines, int CursorRow, int CursorColumn,
        int SavedRow, int SavedColumn, Brush Foreground, Brush Background, bool Bold);

    public bool BracketedPasteEnabled => bracketedPaste;

    private readonly record struct Cell(char Character, Brush Foreground, Brush Background, bool Bold);

    public AnsiTerminalRenderer(RichTextBox target)
    {
        view = target;
        for (var i = 0; i < rows; i++) lines.Add(new List<Cell>());
        Render();
    }

    public void Append(string chunk)
    {
        foreach (var ch in chunk)
        {
            if (inStringControl)
            {
                if (ch == '\a') { inStringControl = false; stringControlEscape = false; }
                else if (stringControlEscape && ch == '\\') { inStringControl = false; stringControlEscape = false; }
                else stringControlEscape = ch == '\u001b';
                continue;
            }
            if (inEscape)
            {
                ConsumeEscape(ch);
                continue;
            }

            if (ch == '\u001b')
            {
                inEscape = true;
                inCsi = false;
                escape.Clear();
                continue;
            }

            switch (ch)
            {
                case '\r': cursorColumn = 0; break;
                case '\n': LineFeed(); break;
                case '\b': cursorColumn = Math.Max(0, cursorColumn - 1); break;
                case '\t': cursorColumn = Math.Min(columns - 1, ((cursorColumn / 8) + 1) * 8); break;
                default:
                    if (!char.IsControl(ch)) Put(ch);
                    break;
            }
        }

        TrimScrollback();
        Render();
    }

    public void Resize(int newColumns, int newRows)
    {
        columns = Math.Clamp(newColumns, 20, 500);
        rows = Math.Clamp(newRows, 5, 200);
        foreach (var line in lines)
            if (line.Count > columns) line.RemoveRange(columns, line.Count - columns);
        if (alternateScreen)
        {
            while (lines.Count < rows) lines.Add(new List<Cell>());
            while (lines.Count > rows) lines.RemoveAt(lines.Count - 1);
        }
        if (primaryScreen is { } saved)
        {
            foreach (var line in saved.Lines)
                if (line.Count > columns) line.RemoveRange(columns, line.Count - columns);
            primaryScreen = saved with { CursorColumn = Math.Clamp(saved.CursorColumn, 0, columns - 1), SavedColumn = Math.Clamp(saved.SavedColumn, 0, columns - 1) };
        }
        cursorColumn = Math.Clamp(cursorColumn, 0, columns - 1);
        TrimScrollback();
        Render();
    }

    public void Clear()
    {
        lines.Clear();
        for (var i = 0; i < rows; i++) lines.Add(new List<Cell>());
        cursorRow = cursorColumn = savedRow = savedColumn = 0;
        Render();
    }

    private void ConsumeEscape(char ch)
    {
        if (!inCsi)
        {
            if (ch == '[') { inCsi = true; return; }
            if (ch is ']' or 'P' or '^' or '_') { inStringControl = true; stringControlEscape = false; inEscape = false; return; }
            if (ch == '7') { savedRow = cursorRow; savedColumn = cursorColumn; }
            else if (ch == '8') { cursorRow = Math.Clamp(savedRow, 0, lines.Count - 1); cursorColumn = Math.Clamp(savedColumn, 0, columns - 1); }
            else if (ch == 'D') LineFeed(); // IND
            else if (ch == 'E') { cursorColumn = 0; LineFeed(); } // NEL
            else if (ch == 'c') Clear(); // RIS
            inEscape = false;
            return;
        }

        if (ch >= '@' && ch <= '~')
        {
            ExecuteCsi(escape.ToString(), ch);
            inEscape = false;
            inCsi = false;
            escape.Clear();
            return;
        }

        if (escape.Length < 128) escape.Append(ch);
        else { inEscape = false; inCsi = false; escape.Clear(); }
    }

    private void ExecuteCsi(string raw, char command)
    {
        var privateMode = raw.StartsWith('?');
        var parameters = raw.TrimStart('?', '>', '!').Split(';')
            .Select(x => int.TryParse(x, out var n) ? n : 0).ToArray();
        int P(int index, int fallback = 1) => index < parameters.Length && parameters[index] > 0 ? parameters[index] : fallback;

        switch (command)
        {
            case 'm': ApplySgr(raw); break;
            case 'A': cursorRow = Math.Max(0, cursorRow - P(0)); break;
            case 'B': cursorRow = Math.Min(lines.Count - 1, cursorRow + P(0)); break;
            case 'C': cursorColumn = Math.Min(columns - 1, cursorColumn + P(0)); break;
            case 'D': cursorColumn = Math.Max(0, cursorColumn - P(0)); break;
            case 'E': cursorRow = Math.Min(lines.Count - 1, cursorRow + P(0)); cursorColumn = 0; break;
            case 'F': cursorRow = Math.Max(0, cursorRow - P(0)); cursorColumn = 0; break;
            case 'G': case '`': cursorColumn = Math.Clamp(P(0) - 1, 0, columns - 1); break;
            case 'H': case 'f':
                cursorRow = Math.Clamp(P(0) - 1 + Math.Max(0, lines.Count - rows), 0, lines.Count - 1);
                cursorColumn = Math.Clamp(P(1) - 1, 0, columns - 1);
                break;
            case 'd': cursorRow = Math.Clamp(P(0) - 1 + Math.Max(0, lines.Count - rows), 0, lines.Count - 1); break;
            case 'J': EraseDisplay(parameters.Length == 0 ? 0 : parameters[0]); break;
            case 'K': EraseLine(parameters.Length == 0 ? 0 : parameters[0]); break;
            case '@': InsertCharacters(P(0)); break;
            case 'P': DeleteCharacters(P(0)); break;
            case 'X': EraseCharacters(P(0)); break;
            case 'L': InsertLines(P(0)); break;
            case 'M': DeleteLines(P(0)); break;
            case 'S': ScrollUp(P(0)); break;
            case 'T': ScrollDown(P(0)); break;
            case 's': savedRow = cursorRow; savedColumn = cursorColumn; break;
            case 'u': cursorRow = Math.Clamp(savedRow, 0, lines.Count - 1); cursorColumn = Math.Clamp(savedColumn, 0, columns - 1); break;
            case 'h': case 'l':
                if (privateMode)
                {
                    var enabled = command == 'h';
                    foreach (var mode in parameters)
                    {
                        if (mode is 47 or 1047 or 1049) SetAlternateScreen(enabled, mode == 1049);
                        else if (mode == 1048)
                        {
                            if (enabled) { savedRow = cursorRow; savedColumn = cursorColumn; }
                            else { cursorRow = Math.Clamp(savedRow, 0, lines.Count - 1); cursorColumn = Math.Clamp(savedColumn, 0, columns - 1); }
                        }
                        else if (mode == 2004) bracketedPaste = enabled;
                    }
                }
                break;
        }
    }

    private void SetAlternateScreen(bool enabled, bool saveCursor)
    {
        if (enabled == alternateScreen) return;
        if (enabled)
        {
            primaryScreen = new ScreenState(
                lines.Select(line => new List<Cell>(line)).ToList(),
                cursorRow, cursorColumn, savedRow, savedColumn,
                foreground, background, bold);
            alternateScreen = true;
            lines.Clear();
            for (var i = 0; i < rows; i++) lines.Add(new List<Cell>());
            cursorRow = cursorColumn = savedRow = savedColumn = 0;
            if (saveCursor) { savedRow = primaryScreen.CursorRow; savedColumn = primaryScreen.CursorColumn; }
        }
        else if (primaryScreen is { } saved)
        {
            lines.Clear();
            lines.AddRange(saved.Lines.Select(line => new List<Cell>(line)));
            cursorRow = Math.Clamp(saved.CursorRow, 0, Math.Max(0, lines.Count - 1));
            cursorColumn = Math.Clamp(saved.CursorColumn, 0, columns - 1);
            savedRow = Math.Clamp(saved.SavedRow, 0, Math.Max(0, lines.Count - 1));
            savedColumn = Math.Clamp(saved.SavedColumn, 0, columns - 1);
            foreground = saved.Foreground; background = saved.Background; bold = saved.Bold;
            primaryScreen = null;
            alternateScreen = false;
        }
        Render();
    }

    private void Put(char ch)
    {
        EnsureRow(cursorRow);
        var line = lines[cursorRow];
        while (line.Count <= cursorColumn) line.Add(BlankCell());
        line[cursorColumn] = new Cell(ch, foreground, background, bold);
        cursorColumn++;
        if (cursorColumn >= columns) { cursorColumn = 0; LineFeed(); }
    }

    private void LineFeed()
    {
        cursorRow++;
        EnsureRow(cursorRow);
        if (alternateScreen && cursorRow >= rows)
        {
            lines.RemoveAt(0);
            lines.Add(new List<Cell>());
            cursorRow = rows - 1;
        }
        else if (cursorRow >= Math.Max(rows, lines.Count)) cursorRow = lines.Count - 1;
    }

    private void EnsureRow(int row)
    {
        while (lines.Count <= row) lines.Add(new List<Cell>());
    }

    private void EraseDisplay(int mode)
    {
        if (mode == 2 || mode == 3)
        {
            var top = Math.Max(0, lines.Count - rows);
            for (var r = top; r < lines.Count; r++) lines[r].Clear();
            if (mode == 3 && top > 0) lines.RemoveRange(0, top);
        }
        else if (mode == 0)
        {
            EraseLine(0);
            for (var r = cursorRow + 1; r < lines.Count; r++) lines[r].Clear();
        }
        else if (mode == 1)
        {
            for (var r = Math.Max(0, lines.Count - rows); r < cursorRow; r++) lines[r].Clear();
            EraseLine(1);
        }
    }

    private void EraseLine(int mode)
    {
        EnsureRow(cursorRow);
        var line = lines[cursorRow];
        if (mode == 2) line.Clear();
        else if (mode == 1)
        {
            for (var i = 0; i <= Math.Min(cursorColumn, line.Count - 1); i++) line[i] = BlankCell();
        }
        else if (cursorColumn < line.Count) line.RemoveRange(cursorColumn, line.Count - cursorColumn);
    }

    private void EraseCharacters(int count)
    {
        EnsureRow(cursorRow);
        var line = lines[cursorRow];
        for (var i = cursorColumn; i < Math.Min(columns, cursorColumn + count); i++)
        {
            while (line.Count <= i) line.Add(BlankCell());
            line[i] = BlankCell();
        }
    }

    private void InsertCharacters(int count)
    {
        EnsureRow(cursorRow);
        var line = lines[cursorRow];
        while (line.Count < cursorColumn) line.Add(BlankCell());
        line.InsertRange(cursorColumn, Enumerable.Repeat(BlankCell(), Math.Min(count, columns)));
        if (line.Count > columns) line.RemoveRange(columns, line.Count - columns);
    }

    private void DeleteCharacters(int count)
    {
        EnsureRow(cursorRow);
        var line = lines[cursorRow];
        if (cursorColumn < line.Count) line.RemoveRange(cursorColumn, Math.Min(count, line.Count - cursorColumn));
    }

    private void InsertLines(int count)
    {
        var top = Math.Max(0, lines.Count - rows);
        for (var i = 0; i < count; i++) { lines.Insert(Math.Clamp(cursorRow, top, lines.Count), new List<Cell>()); }
        while (lines.Count > top + rows) lines.RemoveAt(lines.Count - 1);
    }

    private void DeleteLines(int count)
    {
        for (var i = 0; i < count && cursorRow < lines.Count; i++)
        {
            lines.RemoveAt(cursorRow);
            lines.Add(new List<Cell>());
        }
    }

    private void ScrollUp(int count)
    {
        for (var i = 0; i < count; i++) { lines.RemoveAt(Math.Max(0, lines.Count - rows)); lines.Add(new List<Cell>()); }
    }

    private void ScrollDown(int count)
    {
        for (var i = 0; i < count; i++) { lines.Insert(Math.Max(0, lines.Count - rows), new List<Cell>()); if (lines.Count > MaxScrollbackRows) lines.RemoveAt(0); }
    }

    private Cell BlankCell() => new(' ', foreground, background, bold);

    private void TrimScrollback()
    {
        if (alternateScreen || lines.Count <= MaxScrollbackRows) return;
        var remove = lines.Count - MaxScrollbackRows;
        lines.RemoveRange(0, remove);
        cursorRow = Math.Max(0, cursorRow - remove);
        savedRow = Math.Max(0, savedRow - remove);
    }

    private void Render()
    {
        var document = new FlowDocument { PagePadding = new Thickness(0) };
        foreach (var line in lines)
        {
            var paragraph = new Paragraph { Margin = new Thickness(0), LineHeight = view.FontSize * 1.35 };
            var index = 0;
            while (index < line.Count)
            {
                var cell = line[index];
                var builder = new StringBuilder().Append(cell.Character);
                var next = index + 1;
                while (next < line.Count && line[next].Foreground == cell.Foreground && line[next].Background == cell.Background && line[next].Bold == cell.Bold)
                { builder.Append(line[next].Character); next++; }
                paragraph.Inlines.Add(new Run(builder.ToString()) { Foreground = cell.Foreground, Background = cell.Background, FontWeight = cell.Bold ? FontWeights.Bold : FontWeights.Normal });
                index = next;
            }
            document.Blocks.Add(paragraph);
        }
        view.Document = document;
        view.ScrollToEnd();
    }

    private void ApplySgr(string sequence)
    {
        var values = sequence.Length == 0 ? new[] { 0 } : sequence.Split(';').Select(x => int.TryParse(x, out var n) ? n : 0).ToArray();
        for (var i = 0; i < values.Length; i++)
        {
            var code = values[i];
            if (code == 0) { foreground = BrushFromRgb(232, 226, 243); background = BrushFromRgb(16, 15, 22); bold = false; }
            else if (code == 1) bold = true;
            else if (code == 22) bold = false;
            else if (code == 39) foreground = BrushFromRgb(232, 226, 243);
            else if (code == 49) background = BrushFromRgb(16, 15, 22);
            else if (code is >= 30 and <= 37) foreground = Palette(code - 30, false);
            else if (code is >= 90 and <= 97) foreground = Palette(code - 90, true);
            else if (code is >= 40 and <= 47) background = Palette(code - 40, false);
            else if (code is >= 100 and <= 107) background = Palette(code - 100, true);
            else if ((code == 38 || code == 48) && i + 1 < values.Length)
            {
                var targetForeground = code == 38;
                var mode = values[++i];
                Color? color = null;
                if (mode == 5 && i + 1 < values.Length) color = XtermColor(Math.Clamp(values[++i], 0, 255));
                else if (mode == 2 && i + 3 < values.Length)
                {
                    var r = Math.Clamp(values[++i], 0, 255); var g = Math.Clamp(values[++i], 0, 255); var b = Math.Clamp(values[++i], 0, 255);
                    color = Color.FromRgb((byte)r, (byte)g, (byte)b);
                }
                if (color is { } c) { var brush = new SolidColorBrush(c); brush.Freeze(); if (targetForeground) foreground = brush; else background = brush; }
            }
        }
    }

    private static Brush Palette(int index, bool bright)
    {
        byte[,] normal = { { 0,0,0 }, { 205,49,49 }, { 13,188,121 }, { 229,229,16 }, { 36,114,200 }, { 188,63,188 }, { 17,168,205 }, { 229,229,229 } };
        byte[,] light = { { 102,102,102 }, { 241,76,76 }, { 35,209,139 }, { 245,245,67 }, { 59,142,234 }, { 214,112,214 }, { 41,184,219 }, { 255,255,255 } };
        var table = bright ? light : normal;
        return BrushFromRgb(table[index, 0], table[index, 1], table[index, 2]);
    }

    private static Color XtermColor(int value)
    {
        if (value < 16)
        {
            byte[,] basic = { {0,0,0},{205,0,0},{0,205,0},{205,205,0},{0,0,238},{205,0,205},{0,205,205},{229,229,229},{127,127,127},{255,0,0},{0,255,0},{255,255,0},{92,92,255},{255,0,255},{0,255,255},{255,255,255} };
            return Color.FromRgb(basic[value, 0], basic[value, 1], basic[value, 2]);
        }
        if (value >= 232) { var gray = (byte)(8 + (value - 232) * 10); return Color.FromRgb(gray, gray, gray); }
        var n = value - 16; int[] levels = { 0, 95, 135, 175, 215, 255 };
        return Color.FromRgb((byte)levels[n / 36], (byte)levels[(n / 6) % 6], (byte)levels[n % 6]);
    }

    private static SolidColorBrush BrushFromRgb(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b)); brush.Freeze(); return brush;
    }
}
