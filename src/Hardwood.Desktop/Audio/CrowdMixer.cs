using NAudio.Wave;
using NVorbis;

namespace Hardwood.Desktop.Audio;

/// <summary>
/// The live game's sound, as one NAudio sample provider (44.1 kHz stereo float): the two crowd beds looping all game
/// (streamed from the embedded OGGs with NVorbis), eased toward the mix the view model asks for, the one-shot reactions
/// on top, and the master volume. It needs no audio device, so tests render it offline. Thread-safe: the view model
/// calls <see cref="SetBed"/>/<see cref="Play"/> on the UI thread while the device's thread calls <see cref="Read"/>.
/// </summary>
public sealed class CrowdMixer : ISampleProvider, IDisposable
{
    public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(Synth.Rate, 2);

    private readonly LoopingOgg? _low, _high;
    private readonly Dictionary<Cue, float[][]> _shots = new();
    private readonly List<Voice> _voices = new();
    private readonly object _gate = new();
    private BedLevels _bed, _target;
    private readonly List<(double Age, double Depth)> _groans = new();
    /// <summary>Boos while no boo file is embedded: the low bed swells under the whistle (run 157).</summary>
    private readonly List<(double Age, double Depth)> _swells = new();
    private readonly Dictionary<Cue, int> _turns = new();
    private float[] _lowBuf = Array.Empty<float>(), _highBuf = Array.Empty<float>();
    private bool _disposed;
    /// <summary>The master gain as it ramps (mute, minimise and volume changes glide over about 20 ms, so they don't click).</summary>
    private float _master;
    /// <summary>A clip cut short (the oldest voice stolen, or the reactions stopped) fades over this many frames.</summary>
    private const int CutFade = 441;

    /// <summary>0–1, applied to everything.</summary>
    public double Volume { get; set; } = 0.7;
    public bool Muted { get; set; }
    /// <summary>Run 241: the crowd under a speaking studio desk (1 = full; <see cref="DuckLevel"/> while a voice speaks).</summary>
    public double Duck { get; set; } = 1;
    public const double DuckLevel = 0.35;
    /// <summary>The window is minimised: silence (the beds keep their place).</summary>
    public bool Suspended { get; set; }
    /// <summary>The bed's current (eased) levels, for tests.</summary>
    public BedLevels Bed { get { lock (_gate) return _bed; } }
    public int Voices { get { lock (_gate) return _voices.Count; } }
    /// <summary>The crowd's main reactions sounding now, not fading (run 281: at most one).</summary>
    public int CrowdVoices { get { lock (_gate) return _voices.Count(v => v.Crowd && v.FadeLeft < 0); } }
    /// <summary>The crowd's reactions sounding now, fading ones included (review, run 281: two only inside a cross-fade).</summary>
    public int CrowdVoicesFading { get { lock (_gate) return _voices.Count(v => v.Crowd); } }
    /// <summary>The high bed's lift under a reaction right now (1 = none; run 281, for tests).</summary>
    public double BedLift { get { lock (_gate) return _lifts.Count == 0 ? 1 : _lifts.Max(l => CrowdMix.Lift(l.Age, l.Depth)); } }

    /// <summary>True when the licensed match-day pack (the Splice crowd, court and band, run 160) is in this build: the
    /// release build fetches it from the private repo; dev, CI and fork builds play the M6 files instead.</summary>
    public bool HasPack { get; }

    /// <param name="pack">Where the licensed pack's files come from (tests pass their own; null = the embedded
    /// <c>Licensed.*</c> resources, present only in a release build).</param>
    public CrowdMixer(Func<string, Stream?>? pack = null)
    {
        pack ??= Licensed;
        var bedLow = LoopingOgg.Open(pack("crowd-bed-1.ogg"));
        var bedHigh = bedLow == null ? null : LoopingOgg.Open(pack("crowd-bed-3.ogg"));
        HasPack = bedLow != null && bedHigh != null;
        if (HasPack) { _low = bedLow; _high = bedHigh; }
        else
        {
            bedLow?.Dispose(); bedHigh?.Dispose();
            _low = LoopingOgg.Open(Resource("crowd-bed-low.ogg"));
            _high = LoopingOgg.Open(Resource("crowd-bed-high.ogg"));
        }
        float[][] Pack(double maxSeconds, params string[] files) =>
            HasPack ? files.Select(f => Decode(pack(f), maxSeconds)).Where(x => x.Length > 0).ToArray() : Array.Empty<float[]>();
        float[][] Own(params string[] files) => files.Select(f => Decode(f)).Where(x => x.Length > 0).ToArray();
        float[][] Either(float[][] a, float[][] b) => a.Length > 0 ? a : b;
        string[] Numbered(string stem, int n) => Enumerable.Range(1, n).Select(i => $"{stem}-{i}.ogg").ToArray();

        // The crowd: the Splice arena crowd when the pack is here, else M6's (run 153).
        _shots[Cue.Cheer] = Either(Pack(4.5, "crowd-yeah-1.ogg"), Own("crowd-cheer-1.ogg", "crowd-cheer-3.ogg"));
        _shots[Cue.BigCheer] = Either(Pack(6, "crowd-cheer-1.ogg"), Own("crowd-cheer-2.ogg"));
        _shots[Cue.Erupt] = Either(Pack(7, "crowd-erupt-1.ogg"), _shots[Cue.BigCheer]);
        // Run 295 (A2): the student section's two clips, each to its own use: the stomp is the "DE-FENSE" rhythm; the
        // chant and claps lead the eruption, greet a timeout, jeer an airball and rise behind the basket at a free throw.
        _shots[Cue.Student] = Pack(7, "crowd-student-2.ogg");
        _shots[Cue.Defence] = Pack(9, "crowd-student-1.ogg");
        _shots[Cue.Distract] = _shots[Cue.Student];
        _shots[Cue.Hush] = Array.Empty<float[]>();
        _shots[Cue.Oh] = Pack(3, "crowd-oh-1.ogg");
        _shots[Cue.Applause] = Own("crowd-applause.ogg");
        _shots[Cue.FanWhistle] = Own("crowd-fan-whistle.ogg");
        // Boos: the pack's four; until it's here, the bed swells (run 157).
        _shots[Cue.Boo] = Either(Pack(7.5, Numbered("crowd-boo", 4)), Own(Numbered("crowd-boo", 4)));
        // Run 293 (A1): four referees' whistles in turn (a long trill, a sharp blast, a lower one, a double tweet).
        _shots[Cue.Whistle] = Synth.Whistles();
        _shots[Cue.Buzzer] = new[] { Synth.Buzzer() };
        // The court and the band (run 160): only from the pack, never faked in code (Danny's note).
        _shots[Cue.Bounce] = Pack(1, "court-bounce-1.ogg");
        _shots[Cue.Squeak] = Pack(1, Numbered("court-squeak", 6));
        _shots[Cue.Swish] = Pack(2, "court-swish-1.ogg");
        _shots[Cue.Finish] = Pack(2, "court-shot-bounce-1.ogg");
        _shots[Cue.Rim] = Pack(2.5, Numbered("court-rim", 2));
        _shots[Cue.Backboard] = Pack(2.5, "court-backboard-2.ogg");
        _shots[Cue.Slam] = Pack(2, "court-backboard-1.ogg");
        // Run 293 (A1): the rim's own clips, played lighter and higher (in off the rim) or heavier and lower (back iron).
        _shots[Cue.RimIn] = _shots[Cue.Rim];
        _shots[Cue.BackIron] = _shots[Cue.Rim];
        _shots[Cue.Drumline] = Pack(10, Numbered("band-drumline", 2));
        _shots[Cue.Brass] = Pack(1, "band-brass-stab-1.ogg");
        _shots[Cue.FightSong] = Array.Empty<float[]>();
        _shots[Cue.FightHit] = Array.Empty<float[]>();
    }

    /// <summary>The home band's song (fight songs A, run 161): the whole song and its hit. Without one (the pros, or
    /// while it renders) a fight-song cue plays the drumline instead and a hit plays nothing.</summary>
    public void SetBand(BandSong? song)
    {
        lock (_gate)
        {
            _shots[Cue.FightSong] = song == null ? Array.Empty<float[]>() : new[] { song.Song };
            _shots[Cue.FightHit] = song == null ? Array.Empty<float[]>() : new[] { song.Hit };
            _bandExpected = false;
            // Review (run 161): the tip's song was asked for while the band was still rendering: it starts now, if the
            // ask was in the last few seconds.
            if (song != null && _pendingSong is { } at && (DateTime.UtcNow - at.When).TotalSeconds < PendingSeconds)
            {
                _pendingSong = null;
                Play(Cue.FightSong, at.Gain);
            }
            _pendingSong = null;
        }
    }

    /// <summary>A band is on its way (rendering): until it arrives, a fight-song cue waits rather than play the drumline.</summary>
    public void ExpectBand() { lock (_gate) _bandExpected = true; }
    private bool _bandExpected;
    private (DateTime When, double Gain)? _pendingSong;
    /// <summary>A song asked for this long before the band is ready still plays; later, it's let go.</summary>
    public const double PendingSeconds = 8;

    /// <summary>The bed's target mix; the mixer eases toward it.</summary>
    public void SetBed(BedLevels target) { lock (_gate) _target = target; }

    /// <summary>Play one reaction now, in the middle.</summary>
    public void Play(Cue cue, double gain) => Play(cue, gain, 0);

    /// <summary>Play one sound now. <paramref name="pan"/> is −1 (left) to 1 (right): the court's sounds come from where
    /// the play is (run 160); the crowd is all round.</summary>
    public void Play(Cue cue, double gain, double pan)
    {
        lock (_gate)
        {
            if (cue == Cue.Groan) { _groans.Add((0, gain)); return; }
            // Run 295 (A2): the visitors' trip is over: the students' stomp stops.
            if (cue == Cue.Hush) { foreach (var v in _voices.Where(v => v.Stomp)) v.Cut(HushFade); return; }
            // Run 295: the student section is one group: one sound at a time. The chant (Student) takes over from anything
            // but a chant just begun; the free-throw noise takes over from the stomp or a chant past its first
            // StudentHold s; the stomp takes over from a chant past StudentHold (review: a timeout's cheer mustn't
            // swallow the trip's "DE-FENSE"), never from another stomp.
            if (IsStudents(cue) && _shots.TryGetValue(cue, out var have) && have.Length > 0)
            {
                var singing = _voices.Where(v => v.Students && v.FadeLeft < 0).ToList();
                if (singing.Count > 0)
                {
                    bool takes = cue switch
                    {
                        Cue.Student => !singing.Any(v => !v.Stomp && v.Age < CrowdHold),
                        Cue.Distract => singing.All(v => v.Stomp || v.Age >= StudentHold),
                        _ => singing.All(v => !v.Stomp && v.Age >= StudentHold),
                    };
                    if (!takes) return;
                    foreach (var v in singing) v.Cut(CrossFade);
                }
            }
            if (cue == Cue.Boo && _shots[Cue.Boo].Length == 0) { _swells.Add((0, gain)); return; }
            if (cue == Cue.FightSong && _shots[Cue.FightSong].Length == 0)
            {
                if (_bandExpected) { _pendingSong = (DateTime.UtcNow, gain); return; }
                cue = Cue.Drumline;
            }
            // One song at a time: a new song or hit takes over from one still playing.
            if (cue is Cue.FightSong or Cue.FightHit) foreach (var v in _voices.Where(v => v.Band)) v.Cut();
            if (!_shots.TryGetValue(cue, out var set) || set.Length == 0) return;
            float g = (float)(gain * Level(cue)), strength = (float)(gain * Weight(cue));
            // Run 281 (Danny's Dec 1 note: "the sounds dont really mesh well"): the crowd is one voice. A reaction that
            // lands while a stronger one has only just begun is part of it (no second cheer stacked on the first); a
            // stronger one takes over, and the one it replaces fades out under it rather than running on for 5 s.
            bool crowd = IsCrowdBus(cue);
            if (crowd)
            {
                var live = _voices.Where(v => v.Crowd && v.FadeLeft < 0).ToList();
                // Review: a weaker reaction doesn't cut a stronger one short either until it has had its moment.
                if (live.Any(v => v.Age < CrowdHold && v.Strength >= strength || v.Age < OutrankFor && v.Strength > strength)) return;
                foreach (var v in live) v.Cut(CrossFade);
                // The reaction is the house's: a thin or beaten house cheers softer, as its bed is quieter.
                g *= (float)HouseScale(_target.Total);
                // The bed breathes with it, so the clip rises out of the arena rather than sitting on top of it.
                double lift = Lift(cue);
                if (lift > 0) _lifts.Add((0, lift * Math.Min(1, gain)));
            }
            // The dribbles and squeaks sit under a big reaction (the crowd covers them in a real arena).
            if (cue is Cue.Bounce or Cue.Squeak && _voices.Any(v => v.Crowd && v.FadeLeft < 0 && v.Age < DuckCourtFor && v.Strength >= 0.75f))
                g *= (float)CourtUnderCrowd;
            int turn = _turns.GetValueOrDefault(cue);
            _turns[cue] = turn + 1;
            var clip = set[turn % set.Length];
            // No two plays of a sound are quite alike: a small, fixed step in pitch and level (from a counter, never the
            // engine's random stream), so ten dribbles or a run of cheers don't sound like one sample on repeat. The band
            // keeps its tuning; the referee's whistle and the buzzer are always the same.
            double rate = 1, vary = 1;
            if (Varies(cue)) { int k = _variant++; rate = VaryRate(k); vary = VaryGain(k); }
            rate *= BaseRate(cue);
            g *= (float)vary;
            // At most 8 sounds at once; the oldest court sound gives way first (review: a run of dribbles mustn't cut the
            // eruption or the band), else the oldest.
            // Run 303 (Danny's note B: "need whistles to be consistent"): the referee's whistle and the horn are never the
            // voice that gives way, so a busy moment can't swallow a stoppage's whistle.
            var playing = _voices.Where(v => v.FadeLeft < 0).ToList();
            if (playing.Count >= MaxVoices) Steal(playing).Cut();
            _voices.Add(new Voice(clip, g, pan, rate, crowd ? FadeIn : 0)
            {
                Official = cue is Cue.Whistle or Cue.Buzzer,
                Band = cue is Cue.FightSong or Cue.FightHit,
                Court = IsCourt(cue),
                // Review (run 293): with the dribble running all trip, a bounce or squeak gives way before the net or the rim.
                Footwork = cue is Cue.Bounce or Cue.Squeak,
                Crowd = crowd,
                Students = IsStudents(cue),
                Stomp = cue == Cue.Defence,
                Strength = strength,
            });
        }
    }

    /// <summary>Run 296 (A3): a tune from Danny's private band folder (<see cref="BandLibrary"/>), in place of the fight
    /// song or its hit at that moment. It's the band, so one at a time with the fight song and its hit; it swells in over
    /// 0.1 s and, after <paramref name="holdSeconds"/> (0 = the whole clip), fades under the play over
    /// <see cref="BandFadeOut"/> s.</summary>
    public void PlayPrivate(float[] clip, double gain, double holdSeconds)
    {
        if (clip.Length == 0) return;
        lock (_gate)
        {
            foreach (var v in _voices.Where(v => v.Band)) v.Cut();
            var playing = _voices.Where(v => v.FadeLeft < 0).ToList();
            if (playing.Count >= MaxVoices) Steal(playing).Cut();
            _voices.Add(new Voice(clip, (float)(gain * PrivateLevel), 0, 1, PrivateFadeIn) { Band = true, Private = true, Hold = holdSeconds });
        }
    }

    /// <summary>Run 296: play resumes (the halftime break is over): the band's tune fades out under the crowd.</summary>
    public void FadeBand() { lock (_gate) foreach (var v in _voices.Where(v => v.Private)) v.Cut(BandFadeOut); }

    /// <summary>Run 296 (A3): the private band's level (the live page plays its tunes at gain 1). Its files are levelled to
    /// −14 LUFS like the crowd's cheers, and a home basket's cheer plays at 0.65 × its cue's 0.6 ≈ 0.39; the band sits
    /// about 5 dB under that (the intake's "4–6 dB under the cheers"). Danny's ear decides.</summary>
    public const double PrivateLevel = 0.22;
    /// <summary>Run 296: a band tune fades out over this long when its hold runs out or play resumes.</summary>
    public const double BandFadeOut = 2.0;
    public const double PrivateFadeIn = 0.1;
    /// <summary>Private band tunes sounding now, not fading (tests).</summary>
    public int PrivateVoices { get { lock (_gate) return _voices.Count(v => v.Private && v.FadeLeft < 0); } }

    /// <summary>The court's own sounds (run 160; run 293 adds the rim-in and the back iron).</summary>
    public static bool IsCourt(Cue cue) => cue is Cue.Bounce or Cue.Squeak or Cue.Swish or Cue.Finish or Cue.Rim or Cue.Backboard or Cue.Slam
        or Cue.RimIn or Cue.BackIron;

    /// <summary>Run 295 (A2): the student section's sounds (one at a time).</summary>
    public static bool IsStudents(Cue cue) => cue is Cue.Student or Cue.Defence or Cue.Distract;
    /// <summary>Run 295: the stomp fades over this long when the visitors' trip ends.</summary>
    public const double HushFade = 0.6;
    /// <summary>Run 295 (review): a student chant has this long (s) before the stomp or the free-throw noise may take over.</summary>
    public const double StudentHold = 2.0;

    /// <summary>Run 293 (A1): a sound played from another's clip at its own pitch: in off the rim is lighter and higher,
    /// the back iron heavier and lower.</summary>
    public static double BaseRate(Cue cue) => cue switch { Cue.RimIn => 1.18, Cue.BackIron => 0.8, _ => 1 };

    /// <summary>The crowd's main reactions (run 281): one at a time. The students' chant (it answers the eruption) and a
    /// lone fan's whistle are layers on top, not the crowd's voice.</summary>
    public static bool IsCrowdBus(Cue cue) => cue is Cue.Cheer or Cue.BigCheer or Cue.Erupt or Cue.Oh or Cue.Applause or Cue.Boo;

    /// <summary>How much a reaction outranks another on the crowd's one voice (run 281): the house erupting beats a big
    /// cheer or the boos, which beat a cheer, an "ohh" or applause.</summary>
    public static double Weight(Cue cue) => cue switch
    {
        Cue.Erupt => 1.0,
        Cue.BigCheer or Cue.Boo => 0.8,
        Cue.Cheer => 0.6,
        Cue.Oh => 0.5,
        _ => 0.4,
    };

    /// <summary>A new reaction within this long of a stronger one is part of it (run 281).</summary>
    public const double CrowdHold = 0.9;
    /// <summary>A weaker reaction can't take over from a stronger one younger than this (review, run 281: applause a second
    /// into the eruption mustn't end it).</summary>
    public const double OutrankFor = 2.0;
    /// <summary>A reaction taken over by a stronger one fades out over this long (run 281).</summary>
    public const double CrossFade = 0.35;
    /// <summary>A crowd reaction swells in over this long rather than starting on a hard edge (run 281).</summary>
    public const double FadeIn = 0.08;
    /// <summary>The dribbles and squeaks play at this share for the first <see cref="DuckCourtFor"/> s of a big reaction.</summary>
    public const double CourtUnderCrowd = 0.55, DuckCourtFor = 1.5;

    /// <summary>A reaction's level for the house (run 281): whole in a full, loud house (the bed at 0.75 or more), down to
    /// 0.6 in an empty or silent one. The reactions and the bed come from the same crowd.</summary>
    public static double HouseScale(double bedTotal) => 0.6 + 0.4 * Math.Clamp(bedTotal / 0.75, 0, 1);

    /// <summary>How far the bed lifts under a reaction (0 = not at all; run 281).</summary>
    public static double Lift(Cue cue) => cue switch
    {
        Cue.Erupt => 1.0,
        Cue.BigCheer => 0.7,
        Cue.Cheer => 0.4,
        Cue.Applause or Cue.Oh => 0.25,
        _ => 0,
    };

    /// <summary>The sounds that vary a little each time (run 281): the crowd and the court, not the band, the whistle or the buzzer.</summary>
    public static bool Varies(Cue cue) => cue is not (Cue.FightSong or Cue.FightHit or Cue.Drumline or Cue.Brass or Cue.Whistle or Cue.Buzzer);
    /// <summary>The k-th play's pitch: seven steps between 0.97 and 1.03, in a shuffled order (the first play is the file as it is).</summary>
    public static double VaryRate(int k) => 0.97 + 0.01 * ((k * 3 + 3) % 7);
    /// <summary>The k-th play's level: five steps between 0.88 and 1.0, in another order.</summary>
    public static double VaryGain(int k) => 0.88 + 0.03 * ((k * 2 + 4) % 5);
    private int _variant;
    private readonly List<(double Age, double Depth)> _lifts = new();

    /// <summary>The voice that gives way when all <see cref="MaxVoices"/> are taken: a dribble or squeak, else another court
    /// sound, else the oldest that isn't the band; never the referee's whistle or the horn while anything else plays (run 303).</summary>
    private static Voice Steal(List<Voice> playing)
    {
        var open = playing.Where(v => !v.Official).ToList();
        if (open.Count == 0) return playing[0];
        return open.FirstOrDefault(v => v.Footwork) ?? open.FirstOrDefault(v => v.Court) ?? open.FirstOrDefault(v => !v.Band) ?? open[0];
    }

    /// <summary>Run 303: the referee's whistles and horns playing now (tests).</summary>
    public int OfficialVoices { get { lock (_gate) return _voices.Count(v => v.Official && v.FadeLeft < 0); } }

    /// <summary>At most this many one-shots at once (6 in M6; the court's sounds need a little more room).</summary>
    public const int MaxVoices = 8;

    /// <summary>Each sound's level under its cue's gain.</summary>
    public static double Level(Cue cue) => cue switch
    {
        // Run 281: the whistle and buzzer cut through without stabbing (0.9 → 0.75); the dribbles sit lower (0.45 → 0.32),
        // as in an arena where the crowd covers them; the net and the rim a little lower (0.6 → 0.5); the crowd's one-shots
        // nearer the bed they rise out of (0.75 → 0.65).
        Cue.Whistle or Cue.Buzzer => 0.75,
        Cue.Bounce => 0.32,
        Cue.Squeak => 0.4,
        Cue.Swish or Cue.Finish or Cue.Rim or Cue.Backboard or Cue.Slam => 0.5,
        Cue.RimIn => 0.35,
        Cue.BackIron => 0.6,
        Cue.Drumline or Cue.Brass => 0.6,
        Cue.FightSong or Cue.FightHit => 0.55,
        // Run 295 (A2): the stomp sits under the play; the free-throw noise is the students at one end, not the house.
        Cue.Defence => 0.55,
        Cue.Distract => 0.5,
        _ => 0.65,
    };

    /// <summary>Stop the one-shots (a jump in the game, the final, leaving the page).</summary>
    public void StopReactions() { lock (_gate) { foreach (var v in _voices) v.Cut(); _groans.Clear(); _swells.Clear(); } }   // review: the bed's lift settles on its own (no thump on a jump)

    public int Read(float[] buffer, int offset, int count)
    {
        int frames = count / 2;
        lock (_gate)
        {
            if (_disposed) { Array.Clear(buffer, offset, count); return count; }
            if (_lowBuf.Length < count) { _lowBuf = new float[count]; _highBuf = new float[count]; }
            _low?.Read(_lowBuf, count);
            _high?.Read(_highBuf, count);
            // The bed eases once per 64 frames (1.5 ms): smooth, and cheap.
            const int Block = 64;
            float masterTarget = Muted || Suspended ? 0f : (float)(Math.Clamp(Volume, 0, 1) * Math.Clamp(Duck, 0, 1));
            for (int f0 = 0; f0 < frames; f0 += Block)
            {
                int f1 = Math.Min(frames, f0 + Block);
                double dt = (double)(f1 - f0) / Synth.Rate;
                _bed = CrowdMix.Ease(_bed, _target, dt);
                double dip = 1;
                for (int g = _groans.Count - 1; g >= 0; g--)
                {
                    var (age, depth) = _groans[g];
                    dip = Math.Min(dip, CrowdMix.Groan(age, depth));
                    age += dt;
                    if (age >= CrowdMix.GroanTime) _groans.RemoveAt(g); else _groans[g] = (age, depth);
                }
                double swell = 1;
                for (int g = _swells.Count - 1; g >= 0; g--)
                {
                    var (age, depth) = _swells[g];
                    swell = Math.Max(swell, CrowdMix.Swell(age, depth));
                    age += dt;
                    if (age >= CrowdMix.SwellTime) _swells.RemoveAt(g); else _swells[g] = (age, depth);
                }
                double lift = 1;
                for (int g = _lifts.Count - 1; g >= 0; g--)
                {
                    var (age, depth) = _lifts[g];
                    lift = Math.Max(lift, CrowdMix.Lift(age, depth));
                    age += dt;
                    if (age >= CrowdMix.LiftTime) _lifts.RemoveAt(g); else _lifts[g] = (age, depth);
                }
                // The swell lifts the low bed by part of the whole bed (the murmur turns to a rumble); a reaction's lift
                // raises the high bed (the house's roar under the cheer, run 281).
                float lo = (float)((_bed.Low + (swell - 1) * 0.6 * _bed.Total) * dip), hi = (float)(_bed.High * lift * dip);
                for (int f = f0; f < f1; f++)
                {
                    int i = 2 * f;
                    buffer[offset + i] = (_lowBuf[i] * lo + _highBuf[i] * hi);
                    buffer[offset + i + 1] = (_lowBuf[i + 1] * lo + _highBuf[i + 1] * hi);
                }
            }
            for (int v = _voices.Count - 1; v >= 0; v--)
            {
                var voice = _voices[v];
                // Run 296: a band tune past its hold fades under the play.
                if (voice.Hold > 0 && voice.FadeLeft < 0 && voice.Age >= voice.Hold) voice.Cut(BandFadeOut);
                int clipFrames = voice.Clip.Length / 2;
                for (int f = 0; f < frames; f++)
                {
                    if (voice.FadeLeft == 0) break;
                    int a = (int)voice.Pos;
                    if (a >= clipFrames) break;
                    double u = voice.Pos - a;
                    int b = Math.Min(a + 1, clipFrames - 1);
                    float env = voice.Gain;
                    if (voice.Played < voice.FadeInFrames) env *= (voice.Played + 1) / (float)voice.FadeInFrames;
                    if (voice.FadeLeft > 0) { env *= voice.FadeLeft / (float)voice.FadeLen; voice.FadeLeft--; }
                    float l = (float)(voice.Clip[2 * a] * (1 - u) + voice.Clip[2 * b] * u);
                    float r = (float)(voice.Clip[2 * a + 1] * (1 - u) + voice.Clip[2 * b + 1] * u);
                    buffer[offset + 2 * f] += l * env * voice.Left;
                    buffer[offset + 2 * f + 1] += r * env * voice.Right;
                    voice.Pos += voice.Rate;
                    voice.Played++;
                }
                if ((int)voice.Pos >= clipFrames || voice.FadeLeft == 0) _voices.RemoveAt(v);
            }
            // The master glides to its target over about 20 ms (mute, minimise, the slider), then a soft knee above 0.8,
            // continuous, so a cheer on a loud bed never clips or crackles.
            float step = 1f / 880;
            for (int i = 0; i < count; i += 2)
            {
                _master = _master < masterTarget ? Math.Min(masterTarget, _master + step) : Math.Max(masterTarget, _master - step);
                buffer[offset + i] = Knee(buffer[offset + i] * _master);
                buffer[offset + i + 1] = Knee(buffer[offset + i + 1] * _master);
            }
        }
        return count;
    }

    /// <summary>Unity below 0.8, then a tanh knee toward 1.0: continuous and smooth at the threshold.</summary>
    public static float Knee(float x)
    {
        float a = MathF.Abs(x);
        if (a <= 0.8f) return x;
        return MathF.Sign(x) * (0.8f + 0.2f * MathF.Tanh((a - 0.8f) / 0.2f));
    }

    /// <summary>Under the lock, so the device's thread is never decoding while the readers go.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _low?.Dispose(); _high?.Dispose();
        }
    }

    private sealed class Voice
    {
        public readonly float[] Clip; public readonly float Gain;
        /// <summary>The read position in clip frames (fractional: a play can run a little fast or slow, run 281) and the step.</summary>
        public double Pos; public readonly double Rate;
        /// <summary>Frames played, for the fade-in and the age.</summary>
        public int Played;
        public readonly int FadeInFrames;
        /// <summary>The balance: the middle is whole on both sides; panned, the far side fades (to 0.2 at the edge).</summary>
        public readonly float Left, Right;
        /// <summary>A court sound (stolen first when the voices run out).</summary>
        public bool Court { get; init; }
        /// <summary>Run 303: the referee's whistle or the horn (never the one to give way).</summary>
        public bool Official { get; init; }
        /// <summary>A dribble or a squeak (run 293): the first voice to give way when all are taken.</summary>
        public bool Footwork { get; init; }
        /// <summary>The fight song or its hit (one at a time).</summary>
        public bool Band { get; init; }
        /// <summary>One of the crowd's main reactions (run 281: one at a time).</summary>
        public bool Crowd { get; init; }
        /// <summary>Run 295: the student section (one at a time); <see cref="Stomp"/> is its "DE-FENSE" stomp.</summary>
        public bool Students { get; init; }
        public bool Stomp { get; init; }
        /// <summary>Run 296: a tune from the private band folder, and how long (s) it plays before it fades (0 = all of it).</summary>
        public bool Private { get; init; }
        public double Hold { get; init; }
        /// <summary>Frames left in a cut's fade, or −1 while it plays out; and the fade's length.</summary>
        public int FadeLeft = -1, FadeLen = CutFade;
        /// <summary>Seconds since it started.</summary>
        public double Age => Played / (double)Synth.Rate;
        /// <summary>Its rank on the crowd's one voice: the cue's <see cref="Weight"/> × its gain (run 281).</summary>
        public float Strength { get; init; }
        public Voice(float[] clip, float gain, double pan, double rate = 1, double fadeIn = 0)
        {
            Clip = clip; Gain = gain; Rate = rate;
            FadeInFrames = Math.Max(1, (int)(fadeIn * Synth.Rate));
            pan = Math.Clamp(pan, -1, 1);
            Left = (float)(pan > 0 ? 1 - 0.8 * pan : 1); Right = (float)(pan < 0 ? 1 + 0.8 * pan : 1);
        }
        public void Cut() => Cut(CutFade / (double)Synth.Rate);
        public void Cut(double seconds) { if (FadeLeft < 0) { FadeLen = Math.Max(1, (int)(seconds * Synth.Rate)); FadeLeft = FadeLen; } }
    }

    /// <summary>An embedded crowd OGG (Assets/Audio/Crowd), or null if it's missing.</summary>
    public static Stream? Resource(string file) => Embedded("Crowd." + file);

    /// <summary>A file of the licensed match-day pack, embedded only in a release build (run 160: the release workflow
    /// fetches it from the private <c>hardwood-licensed-audio</c> repo; it's never in the public repo, #1070).</summary>
    public static Stream? Licensed(string file) => Embedded("Licensed." + file);

    private static Stream? Embedded(string suffix)
    {
        var asm = typeof(CrowdMixer).Assembly;
        var name = asm.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)
            && (n.Length == suffix.Length || n[n.Length - suffix.Length - 1] == '.'));
        return name == null ? null : asm.GetManifestResourceStream(name);
    }

    /// <summary>Decode a whole embedded crowd OGG to 44.1 kHz stereo floats (the reactions are short: 2–7 s).</summary>
    public static float[] Decode(string file) => Decode(Resource(file));

    /// <summary>Decode an OGG to 44.1 kHz stereo floats, resampled if it's another rate (the pack is 48 kHz), at most
    /// <paramref name="maxSeconds"/> long with a half-second fade where it's cut. Empty if it's missing or unreadable.</summary>
    public static float[] Decode(Stream? stream, double maxSeconds = double.PositiveInfinity)
    {
        if (stream == null) return Array.Empty<float>();
        using var s = stream;
        try
        {
            using var r = new VorbisReader(s, closeOnDispose: false);
            if (r.Channels != 2 || r.SampleRate < 8000) return Array.Empty<float>();
            long want = double.IsInfinity(maxSeconds) ? long.MaxValue : (long)(maxSeconds * r.SampleRate) * 2;
            var all = new List<float>((int)Math.Min(r.TotalSamples * 2, Math.Min(want, int.MaxValue)));
            var buf = new float[8192];
            int got;
            while (all.Count < want && (got = r.ReadSamples(buf, 0, buf.Length)) > 0)
                all.AddRange(buf.AsSpan(0, (int)Math.Min(got, want - all.Count)).ToArray());
            var raw = all.ToArray();
            if (all.Count >= want) FadeOut(raw, (int)(0.5 * r.SampleRate));
            return r.SampleRate == Synth.Rate ? raw : Resample(raw, r.SampleRate, Synth.Rate);
        }
        catch (Exception) { return Array.Empty<float>(); }
    }

    /// <summary>A linear fade over the last <paramref name="frames"/> frames.</summary>
    private static void FadeOut(float[] stereo, int frames)
    {
        int total = stereo.Length / 2;
        frames = Math.Min(frames, total);
        for (int f = 0; f < frames; f++)
        {
            float g = (float)f / frames;
            int i = 2 * (total - 1 - f);
            stereo[i] *= g; stereo[i + 1] *= g;
        }
    }

    /// <summary>Linear resampling of interleaved stereo (48 → 44.1 kHz for the pack; crowd and court sounds, where it's
    /// inaudible).</summary>
    public static float[] Resample(float[] stereo, int from, int to)
    {
        int inFrames = stereo.Length / 2;
        if (inFrames == 0 || from == to) return stereo;
        int outFrames = (int)((long)inFrames * to / from);
        var o = new float[outFrames * 2];
        double step = (double)from / to;
        for (int f = 0; f < outFrames; f++)
        {
            double x = f * step;
            int a = (int)x; double u = x - a;
            int b = Math.Min(a + 1, inFrames - 1);
            o[2 * f] = (float)(stereo[2 * a] * (1 - u) + stereo[2 * b] * u);
            o[2 * f + 1] = (float)(stereo[2 * a + 1] * (1 - u) + stereo[2 * b + 1] * u);
        }
        return o;
    }

    /// <summary>A bed that loops forever, decoded as it plays (decoding the beds whole would hold 35–70 MB), resampled
    /// to 44.1 kHz as it goes if it's another rate (the pack's beds are 48 kHz).</summary>
    private sealed class LoopingOgg : IDisposable
    {
        private readonly VorbisReader _r;
        private readonly Stream _s;
        private readonly double _step;
        private float[] _src = new float[8192];
        /// <summary>Frames decoded into <see cref="_src"/>, and the read position in source frames (fractional).</summary>
        private int _have; private double _pos;
        private LoopingOgg(Stream s, VorbisReader r) { _s = s; _r = r; _step = (double)r.SampleRate / Synth.Rate; }
        public static LoopingOgg? Open(Stream? s)
        {
            if (s == null) return null;
            try
            {
                var r = new VorbisReader(s, closeOnDispose: false);
                if (r.Channels != 2 || r.SampleRate < 8000) { r.Dispose(); s.Dispose(); return null; }
                return new LoopingOgg(s, r);
            }
            catch (Exception) { s.Dispose(); return null; }
        }

        /// <summary>Read source samples straight from the decoder, looping at the end.</summary>
        private int Raw(float[] into, int at, int count)
        {
            int done = 0, spins = 0;
            while (done < count && spins < 3)
            {
                int got = _r.ReadSamples(into, at + done, count - done);
                if (got <= 0) { _r.SeekTo(0); spins++; continue; }
                done += got; spins = 0;
            }
            return done;
        }

        public void Read(float[] into, int count)
        {
            if (Math.Abs(_step - 1) < 1e-9)
            {
                int done = Raw(into, 0, count);
                if (done < count) Array.Clear(into, done, count - done);
                return;
            }
            int frames = count / 2;
            for (int f = 0; f < frames; f++)
            {
                int a = (int)_pos;
                // Keep two source frames ahead of the read position; slide the window when it runs out.
                if (a + 1 >= _have)
                {
                    int keep = Math.Max(0, _have - a);
                    if (keep > 0) Array.Copy(_src, 2 * a, _src, 0, 2 * keep);
                    _pos -= a; a = 0;
                    int got = Raw(_src, 2 * keep, _src.Length - 2 * keep) / 2;
                    _have = keep + got;
                    if (_have < 2) { Array.Clear(into, 2 * f, count - 2 * f); return; }
                }
                double u = _pos - a;
                into[2 * f] = (float)(_src[2 * a] * (1 - u) + _src[2 * a + 2] * u);
                into[2 * f + 1] = (float)(_src[2 * a + 1] * (1 - u) + _src[2 * a + 3] * u);
                _pos += _step;
            }
        }
        public void Dispose() { _r.Dispose(); _s.Dispose(); }
    }
}
