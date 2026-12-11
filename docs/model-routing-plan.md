# Model routing plan

*From Danny, Dec 11, 2026. For the autopilot, critic and bug hunter tasks.*

## Why this exists

We have four Claude models, and each costs a different amount. Use the cheapest model that can do a job well, and save the expensive one for the jobs where it really makes a difference. This file says which model to use for which kind of work on Hardwood Manager. When you hand work to a subagent, this file is your standing permission to choose its model, including a more capable one than your own in the cases listed below.

## The four models

| Model | Agent `model` value | Price per 1M tokens (in / out) | Strength |
|---|---|---|---|
| Fable 5.2 | `fable` | about $8 / $40 | Best judgment, hardest reasoning, big design calls |
| Opus 5.5 | `opus` | about $4 / $20 | Strong all-round coder; the default |
| Sonnet 5.5 | `sonnet` | about $2 / $10 | Routine code and writing, done fast |
| Haiku 5.5 | `haiku` | about $0.10 / $0.50 | Simple, repetitive work at huge volume |

Prices are from public listings and may change. What matters is the rough ratio: Fable costs about 2x Opus, and Haiku costs a tiny fraction of either.

## The rule

1. **Use Opus by default.** If you're not sure, use Opus.
2. **Move up to Fable** when the job is mostly judgment, the design is hard to undo, or Opus has already failed at it once.
3. **Move down to Sonnet or Haiku** when the job repeats many times, follows a clear pattern, or is easy to check.

## Which model for which job

### Use Fable (`fable`)

- Designing a new system before any code is written. Examples: the Legacy mode data model, how college-to-pro careers carry over, how hometown ties affect free agency (see `docs/career-ties-plan.md`).
- Changes to the core sim engine that could shift league-wide stats, such as possessions, shot selection, aging curves or ratings progression.
- Reviews of quality and feel against Football Manager, Draft Day Sports and Basketball GM (`claude/commercial-quality-plan.md`).
- A bug that Opus tried to fix and failed, or one whose cause is still unclear after an hour.

### Use Opus (`opus`)

- Building features from a design that's already agreed.
- Normal bug fixes, refactors and test writing.
- Reading play-test and bug-hunt results to find root causes.
- Code review of your own PRs before opening them.

### Use Sonnet (`sonnet`)

- Mechanical edits across many files, such as renames, moving code or updating call sites.
- Running scripted seasons and careers and summarizing what happened. Hand the interesting findings back to Opus.
- Writing or updating docs and changelogs.
- First drafts of UI text and menus.

### Use Haiku (`haiku`)

- Generating flavor content in bulk: player backstories, news headlines, coach bios, scouting blurbs, rivalry notes. This is the "living universe" layer, so we'll need thousands of short pieces.
- Tagging, sorting or checking large lists, such as name lists, hometowns and college rosters.
- Quick yes/no checks on generated content, like "Does this headline mention the right team?"

Always spot-check a sample of bulk Haiku output with Opus before merging it.

## How to apply it

- **Within one run:** plan with the right model, then hand off. A good pattern is a Fable or Opus subagent that writes a short plan, Sonnet or Haiku subagents that do the repetitive parts, and Opus that checks and merges the result.
- **Try effort before upgrading:** if a cheaper model's output is weak, rerun it at higher effort first. Move up a model only if that still fails.
- **Write it down:** in each run's log, note any time you chose Fable and why, in one line. If a cheaper model's output had to be redone, note that too, so we can adjust this plan.
- **Don't overspend:** never use Fable for routine work just because it's available. Never use Haiku for engine logic or anything that saves data.

## Suggested defaults for the scheduled tasks

| Task | Main model | Hands off to |
|---|---|---|
| Autopilot | Opus | Fable for design or engine changes; Sonnet for mechanical edits; Haiku for flavor content |
| Critic | Fable | Sonnet to run play sessions it then judges |
| Bug hunter | Opus | Sonnet to run bulk careers; Fable for bugs Opus can't crack |

Danny sets each task's main model in its settings. This file covers the subagents you choose yourself.
