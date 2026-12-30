using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Desktop.PixelArt;

namespace Hardwood.Desktop.ViewModels;

/// <summary>
/// Visual run V10 (`claude/danny-pixel-match-view-dec25.md`, PV8): the big moments of the pixel view, before the tip (a banner, the seniors, a former star, the fives) and after the last horn (the trophy). The engine isn't stepped while
/// one is on, so the game is the same with it, without it or skipped. Regular nights have none and start right away; the disc view never has one.
/// </summary>
public sealed partial class LiveGameViewModel
{
    [ObservableProperty, NotifyPropertyChangedFor(nameof(MomentUp), nameof(MomentSkipText), nameof(MomentSkipTip))] private PixelProgram? _moment;
    /// <summary>How far into it the picture is, in the watcher's seconds, at any speed of play.</summary>
    [ObservableProperty] private double _momentAt;
    public bool MomentUp => Moment != null;
    public string MomentSkipText => Moment?.Pregame == false ? "To the result" : "Skip to the tip";
    public string MomentSkipTip => Moment?.Pregame == false ? "Leave the floor for the result" : "Leave the introductions and start the game";
    /// <summary>It has been on, or the game was begun another way: it isn't shown again.</summary>
    private bool _introPassed;
    /// <summary>Visual run V19: the call of the result, which is what stays on the commentary bar once the closing show is over.</summary>
    private (string Said, bool Big)? _lastWord;

    private PixelProgram? Made(Func<PixelProgram?> how) { try { return PixelView && MatchFrame != null ? how() : null; } catch (Exception e) { Hardwood.Core.Diagnostics.Log.Caught("LiveGame.Moment", e); return null; } }
    private int NumberOf(Hardwood.Core.Model.Player p) => Numbers.GetValueOrDefault(p);

    /// <summary>One frame of a moment, if one is on or due; false: the game goes on.</summary>
    private bool PlayMoment(double real)
    {
        if (Moment == null)
        {
            if (_introPassed) return false; _introPassed = true;
            if (Complete || _possIndex > 0 || _script != null || _live.Period != 0 || Made(() => PixelProgram.Before(PixelNight, MatchFrame!.Who, NumberOf)) is not { } show) return false;
            ClosePregame(); MomentAt = 0; Moment = show;
        }
        else MomentAt = Math.Min(Moment.Length, MomentAt + real);
        if (Moment.Says(MomentAt) is { Length: > 0 } line && line != Commentary) { Commentary = line; CommentaryBig = false; }
        if (MomentAt < Moment.Length) return true;
        EndMoment(); return true;
    }

    /// <summary>The trophy, when the game just finished won it, or (visual run V19) the handshakes and the player of the game after one watched to its horn; false: straight to the boards.</summary>
    private bool OpenTrophy(bool simmed = false)
    {
        // (Simulated, the picture is from before the end: the fives and the score on the arena's own board are the final ones.)
        if (simmed && PixelView && PixelNight is { } n && (_live.HomeScore > _live.AwayScore ? n.HomePrize : n.AwayPrize).Length > 0) try { MatchFrame = StillFrame(); } catch (Exception e) { Hardwood.Core.Diagnostics.Log.Caught("LiveGame.Moment", e); }
        if (Made(() => simmed ? PixelProgram.After(PixelNight, _live.HomeScore > _live.AwayScore, MatchFrame!.Who, NumberOf) : PixelProgram.Closing(PixelNight, _live.HomeScore > _live.AwayScore, MatchFrame!.Who, NumberOf, StarOfTheGame(), PixelMob.Winner(_live.Result.Plays, _live.Result.Periods)?.Who)) is not { } show) return false;
        ClosePregame(); EndBreakCard(); ClearPop();   // (simulated from the pregame boards or a break: nothing of theirs stays over it)
        _lastWord = (Commentary, CommentaryBig); MomentAt = 0; Moment = show; _sw.Restart(); _lastFrame = TimeSpan.Zero; _timer.Start(); return true;
    }

    /// <summary>Visual run V19: the man the final board names, with the numbers it gives him.</summary>
    private PixelStar? StarOfTheGame()
    {
        if (Hardwood.Core.Season.PostgameDesk.PlayerOfTheGame(_live.Result) is not var (box, l)) return null; bool home = box == _live.Result.Home;
        return new(l.Player, home, box.Team.Abbreviation, new[] { ($"{l.Points}", "POINTS"), ($"{l.Rebounds}", "REBOUNDS"), ($"{l.Assists}", "ASSISTS"), l.ThreePA >= 3 ? ($"{l.ThreePM}-{l.ThreePA}", "THREES") : ($"{l.FGM}-{l.FGA}", "FIELD GOALS") });
    }

    private void EndMoment()
    {
        if (Moment is not { } show) return; Moment = null; if (show.Pregame) return;
        if (_lastWord is { } word) (Commentary, CommentaryBig, _lastWord) = (word.Said, word.Big, null);
        _timer.Stop(); ShowBreakCard(final: true); OpenFinal();
    }

    /// <summary>The game is begun without it: by a step, or simulated.</summary>
    private void PassIntro() { _introPassed = true; if (Moment is { Pregame: true }) EndMoment(); }

    /// <summary>On to the tip (the game plays on, if it was playing), or to the result.</summary>
    [RelayCommand] private void SkipMoment() => EndMoment();
}
