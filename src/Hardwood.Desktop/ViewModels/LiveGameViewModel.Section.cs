using Hardwood.Core.College;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Visual run V16: the home student section's tradition in the commentary: the roll call before the tip, the bounce at the first timeout of a half, the keys once in the last minute of a safe home win. The pixel view shows the same three (<c>PixelCrowd</c>).</summary>
public sealed partial class LiveGameViewModel
{
    private StudentSection? _section; private int _bounced; private bool _keysOut;

    private void SectionNotes(List<string> notes, bool timeout, double clock, int homeLead)
    {
        if (_section == null) return; int half = _scriptPeriod <= 1 ? 1 : 2;
        if (timeout && _bounced < half && _section.AtTimeout(half) is { } bounce) { notes.Add(bounce); _bounced = half; }
        if (!_keysOut && _section.Late(_scriptPeriod >= _live.Result.Periods, clock, homeLead) is { } keys) { notes.Add(keys); _keysOut = true; }
    }
}
