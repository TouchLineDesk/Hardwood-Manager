using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Hardwood.Core.College;
using Hardwood.Core.Engine;
using Hardwood.Core.Graphics;
using Hardwood.Core.Model;
using Hardwood.Core.Portraits;
using Hardwood.Core.Presentation;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.PixelArt;
using Hardwood.Desktop.ViewModels;
using Xunit;

namespace Hardwood.Tests.FreeThrows;

/// <summary>Opt-in (HW_SCREENSHOT_DIR): a free throw in both match views, from the whistle to the rebound, for looking at.</summary>
[Collection(SharedUiState.Name)]
public class FreeThrowPictureTests
{
    [AvaloniaTheory]
    [InlineData("nba")] [InlineData("college")]
    public void Pictures(string which)
    {
        if (Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is not { Length: > 0 } dir) return;
        Directory.CreateDirectory(dir);
        var (rules, marks) = which == "nba" ? (Rules.Nba, CourtMarkings.Nba) : (Rules.College, CourtMarkings.College);
        int shown = 0;
        MovementProbe.Play(4, c =>
        {
            // One made and one that is rebounded.
            var throws = c.Ball.Where(b => b.FreeThrow).ToList(); if (throws.Count == 0 || shown > 1) return;
            bool board = c.Input.Events.Zip(c.Input.Events.Skip(1)).Any(p => p.First.Kind == PlayKind.FreeThrow && p.Second.Kind is PlayKind.OffensiveRebound or PlayKind.DefensiveRebound);
            if (shown == 1 && !board) return;
            int n = shown++;
            double from = c.Actions.First(a => a.Tag == "line-up").T, up = throws[0].T0, last = throws[^1].T0;
            var dress = new ArenaDress("#007A33", "#BA9653", "#F4F1EA", "BOSTON", "CELTICS", "", null, "BOS", which == "college");
            var pixels = new PixelMatch(new PixelArena(PixelCourt.House(dress, marks, 0xFF007A33, 0xFFF2F4F8)), PixelKit.Of(0xFF007A33, 0xFFBA9653), PixelKit.Of(0xFFF2F4F8, 0xFF00538C), p => PlayerLook.Of(p, new DateOnly(2026, 11, 5)), p => p.Id % 55);
            var stops = new[] { from, from + (up - from) * 0.4, from + (up - from) * 0.7, up, last + 0.5, last + 1.0, last + 1.5, last + 2.0 }.Select(t => Math.Min(t, c.Length)).ToArray();
            for (double t = 0; t <= c.Length; t += 1 / 30.0)
            {
                var px = pixels.Draw(c.Sample(t));
                for (int k = 0; k < stops.Length; k++)
                {
                    if (stops[k] < t || stops[k] >= t + 1 / 30.0) continue;
                    using (var map = new WriteableBitmap(new PixelSize(px.W, px.H), new Vector(96, 96), Avalonia.Platform.PixelFormat.Bgra8888, Avalonia.Platform.AlphaFormat.Opaque))
                    {
                        using (var l = map.Lock()) for (int y = 0; y < px.H; y++) Marshal.Copy(MemoryMarshal.Cast<uint, byte>(px.Px.AsSpan(y * px.W, px.W)).ToArray(), 0, l.Address + y * l.RowBytes, px.W * 4);
                        map.Save(Path.Combine(dir, $"{which}{n}-pixel-{k}.png"));
                    }
                    var court = new MatchCourt { Width = 1160, Height = 760, Dress = dress, Markings = marks, HomeKit = Color.Parse("#007A33"), HomeTrim = Color.Parse("#BA9653"), AwayKit = Color.Parse("#F2F4F8"), AwayTrim = Color.Parse("#00538C"), Frame = c.Sample(t) };
                    court.Measure(new Size(1160, 760)); court.Arrange(new Rect(0, 0, 1160, 760));
                    using var shot = new RenderTargetBitmap(new PixelSize(1160, 760)); shot.Render(court); shot.Save(Path.Combine(dir, $"{which}{n}-disc-{k}.png"));
                }
            }
        }, stoppages: true, rules: rules);
        Assert.Equal(2, shown);
        Assert.Null(MatchCourt.LastRenderError);
    }
}
