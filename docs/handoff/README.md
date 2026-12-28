# Handoff

Write-ups too long for a line in [TODO.md](../../TODO.md): a plan, an audit, or a problem found while working on something else. Each file is one piece of work, with what is wrong or wanted, the evidence, and the fix. Its TODO.md item links to it; take the item off, and delete the file, in the commit that lands the last of it.

| File | What | Kind | Status |
|---|---|---|---|
| [decision-model.md](decision-model.md) | Laya, and what to ask a decision model, measured against a local laya-serve | Plan | Open: all but Laya landed; next steps proposed |
| [assistant-says-what-it-can-do.md](assistant-says-what-it-can-do.md) | The assistant answers what it can do, and offers plugin authoring when a .NET SDK is present | Plan | Open |
| [assistant-request-cost.md](assistant-request-cost.md) | The assistant spends requests and tokens it does not need | Issue | Open: four of eight fixed |
| [mcp-session-bugs.md](mcp-session-bugs.md) | Driving the editor over MCP: `reset` and edits reach the canvas unasked, `propose` after a failed edit, Loudness wrong on `main`, and lesser bugs | Issue | Open |
| [grab-the-output.md](grab-the-output.md) | Grab the picture or the sound and the knobs move: derivatives through the patch | Plan | Open, parked; spiked |
| [android-editor.md](android-editor.md) | An Android editor: a third shell beside the desktop and the page | Plan | Open, parked |
| [ios-editor.md](ios-editor.md) | An iPhone and iPad editor: what differs from Android | Plan | Open, parked |
| [frame-sequences.md](frame-sequences.md) | A Path that plays a numbered sequence of drawings, a frame at a time, so the animation is the music | Plan | Open |
| [tempo-following.md](tempo-following.md) | What is left of following music by ear: where the bar starts, the tempo's octave, and a real microphone | Plan | Open: the beat itself landed (ADR-0246) |
| [module-packs.md](module-packs.md) | Module plugins written in the text, so they install where a DLL cannot load | Plan | Open: packs and Effects landed; the other plugins' modules are left |
| [youtube-videos.md](youtube-videos.md) | Videos for the YouTube channel: how one is made, what was made, what is proposed | Backlog | Open, grows |
| [tests-audit.md](tests-audit.md) | Where the tests are weakest, and what would fix each point | Audit | Open: what is left needs a seam, a workload or a fixture |
| [pipeline-audit.md](pipeline-audit.md) | Where the pipeline is weakest, and what would fix each point | Audit | Open |
| [asio-amd-crash.md](asio-amd-crash.md) | Rain on a Window on ASIO4ALL crashes inside AMD's OpenGL driver | Issue | Open: needs a session on the Windows machine |
| [vj-output.md](vj-output.md) | The picture into Resolume and other VJ software over Syphon, Spout and NDI, as plugins on one picture-output contract | Plan | Open: the contract's pixel half landed |
| [microsoft-store.md](microsoft-store.md) | Flyback Modular on the Microsoft Store: the submission steps left to the user | Plan | Open: waits on the user |

Severity, for an issue: **Critical**, act now; **High**, a security or data problem in a release; **Medium**, wrong behavior or real risk; **Low**, friction or latent risk.

## Adding one

A problem found out of scope is said in the reply first. When the user wants it kept, write it here, add its row above, and add a TODO.md item that links to it.

Name the file for the work (`touch-bugs.md`), not a number. Open with the date, the commit it was written against, and the line saying it is on TODO.md and when to delete it. For an issue, this outline:

```markdown
# Title stating what is wrong

Found on YYYY-MM-DD, on `main` at `<commit>`. It is on TODO.md; take it off there, and
delete this file, in the commit that lands it.

- **Severity:** Critical | High | Medium | Low
- **Status:** Open | In progress (branch) | Done (commit)

## What is wrong
## Evidence
## Impact
## Suggested fix
```

Say what was confirmed by running it and what only by reading the code.
