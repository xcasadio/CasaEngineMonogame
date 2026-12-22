<!-- Template. Copy it, replace every <placeholder>, delete every HTML comment.
     Keep one section per heading, in this order, none added and none removed.
     A section that does not apply to the system stays, with the single line "Not applicable: <reason>".
     Audience: new users. A tutorial exists only if the features it needs exist. Prefer an existing demo or sample over an artificial example. Work on a temporary copy of a sample of Projects/, outside the repository. A step an agent could not replay is marked as such. A fact observed on replay that limits a step (a side effect, a file rewritten) is written in the section of that step: the template has no limitations section.
-->

# <Tutorial title>

> **Status:** <Implemented | Partial | Design only>
> **Verified against:** `<short sha of HEAD at verification time>`
> **Verification:** <code, build, tests, demo, editor, manual check missing: only what was really done>
> **Summary:** <one or two sentences: what the document covers>
> **Code:** <paths and symbols>

<!-- PSX imitation (only when established, never when only suspected). One line under the summary of the section concerned:
     > **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (<which one>). See [the review](../audits/retrodoc-review-<slug>.md). -->

<!-- Limitation that comes from a review audit: write it as a plain statement, then the link, for example:
     "<Behaviour> does not <expected>: <fact seen in the code>. See [the review](../audits/retrodoc-review-<slug>.md)." -->

## Final objective

<!-- What the reader has at the end, in one or two sentences. Proof: the result was obtained when the tutorial was replayed. -->

## Difficulty

<!-- Beginner, intermediate or advanced, and the time it takes. Proof: judged from the replay. -->

## Prerequisites

<!-- Tools, builds, knowledge and other tutorials needed. Proof: commands and versions found in the repository. -->

## Starting project or scene

<!-- The sample or demo to copy, with its path under Projects/ or CasaEngine.Demos, and how to copy it. Proof: the path exists. -->

## Ordered steps

<!-- Numbered steps, one action each, with the exact labels or commands. Proof: each step was replayed as written, or is marked "Not replayed: <reason>"; a step replayed by another means (a remote command in place of a click) says so, at the step or in one short list at the end of the section. The command written in a step is the command that was replayed: any option the replay added (for example --remote) is written too. -->

## Editor actions

<!-- The editor operations used, by their real labels, with a link to the editor guide. Proof: labels found in the code or driven through the remote control. -->

## Required C#

<!-- The code the reader writes or reads, complete enough to compile. Proof: it comes from a demo, a sample or a test, and its origin is cited. -->

## Expected result

<!-- What the reader sees when the steps are done. Proof: observed on replay; a screenshot when one exists. -->

## Verification method

<!-- How the reader checks the result (what to look at, a command, a value). Proof: the method was used on replay. -->

## Screenshots

<!-- Real screenshots taken by automation, one line each in docs/images/README.md; say whether replaying the row takes the screenshot again. Proof: file under docs/images/tutorials/, named <slug>-<name>.png. A screenshot out of reach is not drawn and not described here: report it to the coordinator, who records it in docs/documentation-coverage.md. With no screenshot at all, write "Not applicable: <reason>". -->

## Links

<!-- The engine guide, the editor guide, the architecture document, the sample. Proof: relative links that resolve. -->
