# ADR-0620: The editor builds the scripts in the background

- **Status**: Accepted
- **Date**: 2027-01-01
- **Source**: this chantier: `openspec/changes/build-scripts-in-background/design.md` (D1 to D6), and the author's answers recorded in its `tasks.md`

## Context

`File > Build Scripts`, and Play after a change, ran `dotnet build` on the thread of the editor: the window did not redraw until it ended, up to 180 s.

## Decision

- A rebuild has three steps: prepare on the thread of the editor, compile on another thread from those values only, load on the thread of the editor. The load waits for the end of a drag or of a field being typed in, the Arguments field of Play excepted.
- Play asked for before the build is over starts by itself once it is loaded, with the world as it is then. A source changed meanwhile is built again first, once only: a file dated in the future must not hold Play back for ever. Play or Stop asked again takes the request back; the build goes on. A failed build does not start Play and the old code stays.
- A project that is closed or changed abandons its build: its result is never loaded, and the compiler is not killed. Closing the editor cancels every build it still waits for and stops the `dotnet` process it started, that one alone, never its tree, because that could stop a build server others use. The 180 s limit holds while the editor lives. The builds of one csproj run one after the other, also across two runs of the editor, and a built assembly is dated at the start of its build. A plugin build first waits for the compilers left on all its modules, since an editor module also compiles the runtime module it references.
- The remote command `play.start` answers once Play has started or not, within 200 s.
- Once `dotnet` has ended, the end of its output is waited for 5 s at most.

A window of progress that blocks the editor was rejected: the author would wait as long.

## Consequences

- The world can be edited during a build. Its undo history is emptied when the scripts are loaded, later than the click.
- Between two editors on one project, the file that names the running compiler is written after it starts: two builds asked at nearly the same moment can run side by side and one can fail.
- An editor that is killed stops nothing, and what `dotnet` had started itself (build server, `Exec` target) goes on after the editor is closed.
- `casa-editor` without `--timeout` waits 120 s for `play.start`, less than the command.
- The creation of a project still builds on the thread of the editor.
