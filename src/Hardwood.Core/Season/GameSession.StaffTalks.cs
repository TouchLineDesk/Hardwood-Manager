using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>
/// Staff contract talks (Danny's `danny-choices-dec16`, run 459): negotiate a coach's or staff member's wage, years and post, as
/// you negotiate a player's. "Hire on his terms" and "Extend" still sign at his opening ask; an offer of your own goes through
/// <see cref="StaffTalks"/>. The rounds live in the session (as player talks do: a reload starts the rounds over); a man who
/// ended the talks won't talk again until the next season, and that is saved.
/// </summary>
public sealed partial class GameSession
{
    private readonly Dictionary<int, int> _staffRounds = new();
    private (int Season, int Club) _staffRoundsFor = (int.MinValue, int.MinValue);

    private int StaffClubId => Employed ? HumanTeam.Id : -1;

    /// <summary>A new season or a new club: everyone talks again (the rounds live in the session; who ended the talks is saved,
    /// review of run 459, so a reload can't reopen them).</summary>
    private void StaffTalksSeason()
    {
        var now = (League.Season, StaffClubId);
        if (_staffRoundsFor != now) { _staffRoundsFor = now; _staffRounds.Clear(); }
        var off = League.StaffTalksOff;
        if (off.Season != League.Season || off.ClubId != StaffClubId) { off.Season = League.Season; off.ClubId = StaffClubId; off.Ids.Clear(); }
    }

    /// <summary>Do staff deals run out here (and so do the years matter)? Only in the NBA (run 367).</summary>
    public bool StaffYearsMatter => InNabl;

    /// <summary>His pay for a post at your club (the market's curve by his rating for that post; your league's scale abroad).</summary>
    public long StaffPayFor(Staff st, StaffRole role) => !Abroad ? StaffTalks.PayFor(st, role)
        : Math.Max(1_000, (long)Math.Round(StaffTalks.PayFor(st, role) * Budgets.StaffScale(MySalaryScale) / 1000) * 1000);

    /// <summary>Is he one of yours (a renewal) rather than a candidate?</summary>
    public bool IsMyStaff(Staff st) => Employed && st.TeamId == HumanTeam.Id && HumanTeam.Staff.Contains(st);

    /// <summary>Has he ended the talks this season?</summary>
    public bool StaffTalksOver(Staff st) => League.StaffTalksOff.Bars(st.Id, StaffClubId, League.Season);

    /// <summary>The rounds of talks with him so far (0 = none, or he signed).</summary>
    public int StaffTalkRound(Staff st) { StaffTalksSeason(); return _staffRounds.GetValueOrDefault(st.Id); }

    /// <summary>Null if you can talk to him; else why not (out of work, gone, won't come, ended the talks, nothing to extend).</summary>
    public string? StaffCannotTalk(Staff st)
    {
        if (!Employed) return "You aren't coaching a club right now.";
        if (StaffTalksOver(st)) return $"{st.Name} has ended the talks: he won't talk to you again this season.";
        if (IsMyStaff(st)) { var r = StaffRenewal(st); return r.Willing ? null : r.Text; }
        if (!League.FreeStaff.Contains(st)) return $"{st.Name} is no longer available.";
        var a = Interview(st);
        return a.Willing ? null : a.Text;
    }

    /// <summary>
    /// His opening ask for a post: a candidate's is the interview's terms for that post (his pay there, the step-down premium
    /// to a smaller club, the post's own premium); one of yours asks his renewal terms and keeps his post.
    /// </summary>
    public StaffOffer StaffOpening(Staff st, StaffRole? role = null)
    {
        if (IsMyStaff(st)) { var r = StaffRenewal(st); return new StaffOffer(r.Wage, Math.Max(1, r.Years), st.Role); }
        var post = role ?? st.Role;
        double gap = Standing(st) - ClubPull;
        long wage = (long)(StaffPayFor(st, post) * (1 + Math.Max(0, gap) / 60.0) * (1 + StaffTalks.Premium(st, post)) / 1000) * 1000;
        return new StaffOffer(wage, st.Age(Today) < 50 ? 3 : 2, post);
    }

    /// <summary>What he'd ask right now for these years and this post (the talks panel's live line).</summary>
    public long StaffAskNow(Staff st, int years, StaffRole role)
    {
        var o = StaffOpening(st, role);
        return StaffTalks.Ask(o.Wage, o.Years, years, StaffYearsMatter, StaffTalkRound(st));
    }

    /// <summary>
    /// Make him an offer: a wage a year, the years (NBA only) and, for a candidate, the post. He signs at once, counters, or ends
    /// the talks (posted to the inbox). A post he won't take costs no round. One of yours keeps his post.
    /// </summary>
    public StaffReply OfferStaff(Staff st, long wage, int years, StaffRole role)
    {
        StaffTalksSeason();
        bool renewal = IsMyStaff(st);
        if (renewal) role = st.Role;
        var open = StaffOpening(st, role);
        if (StaffCannotTalk(st) is { } why) return new StaffReply(false, false, open.Wage, open.Years, why, CostsRound: false);
        if (!renewal && StaffTalks.RoleRefusal(st, role, CollegeWords) is { } no) return new StaffReply(false, false, open.Wage, open.Years, no, CostsRound: false);
        years = StaffYearsMatter ? Math.Clamp(years, 1, 5) : open.Years;
        wage = Math.Max(0, wage / 1000 * 1000);
        int round = _staffRounds.GetValueOrDefault(st.Id);
        var reply = StaffTalks.Respond(st, open.Wage, open.Years, wage, years, StaffYearsMatter, ref round);
        if (round == 0) _staffRounds.Remove(st.Id); else _staffRounds[st.Id] = round;
        if (reply.WalkedAway)
        {
            StaffTalksSeason();
            League.StaffTalksOff.Ids.Add(st.Id);
            _staffRounds.Remove(st.Id);
            League.StaffShortlist.Remove(st.Id);
            Post($"Talks off: {st.Name}", reply.Text + (renewal ? $" He leaves when his deal ends in the summer of {StaffDealEnds(st)}." : ""), "Staff");
            SaveNow();
        }
        else if (reply.Accepted)
        {
            if (renewal)
            {
                st.Salary = wage;
                st.ContractYears += years;
                Post($"{st.Name} extends", $"{st.Name} ({Staff.RoleWords(st.Role, CollegeWords)}) has signed on until {StaffDealEnds(st)}: {Budgets.Wage(wage)} a year.", "Staff");
                SaveNow();
            }
            else
            {
                var was = st.Role;
                st.Role = role;
                if (!HireStaff(st, wage, years)) { st.Role = was; return new StaffReply(false, false, open.Wage, open.Years, $"{st.Name} is no longer available.", CostsRound: false); }
                League.StaffShortlist.Remove(st.Id);
                SaveNow();
            }
        }
        return reply;
    }
}
