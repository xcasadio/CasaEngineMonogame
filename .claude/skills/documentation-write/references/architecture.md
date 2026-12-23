<!-- Template. Copy it, replace every <placeholder>, delete every HTML comment.
     Keep one section per heading, in this order, none added and none removed.
     A section that does not apply to the system stays, with the single line "Not applicable: <reason>".
     Audience: contributors and AI agents. Describe what exists. ADR are referenced, never copied. No new architecture, no invented historical intent: when the code shows how it works but not why, say so. Add a Mermaid diagram where it helps (dependencies, data flow, update or render order).
-->

# <System name> architecture

> **Status:** <Implemented | Partial | Design only>
> **Verified against:** `<short sha of HEAD at verification time>`
> **Verification:** <code, build, tests, demo, editor, manual check missing: only what was really done>
> **Summary:** <one or two sentences: what the document covers>
> **Code:** <paths and symbols>

<!-- PSX imitation (only when established, never when only suspected). One line under the summary of the section concerned:
     > **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (<which one>). See [the review](../audits/retrodoc-review-<slug>.md). -->

<!-- Limitation that comes from a review audit: write it as a plain statement, then the link, for example:
     "<Behaviour> does not <expected>: <fact seen in the code>. See [the review](../audits/retrodoc-review-<slug>.md)." -->

## Solutions and projects

<!-- Which solutions and projects hold the system, and what each one contains. Proof: .sln and .csproj files read. -->

## Runtime and editor boundary

<!-- What belongs to the runtime and what to the editor or tooling, and where the line is. Proof: project references and namespaces. -->

## Dependencies

<!-- What the system depends on and what depends on it. Proof: project and type references; CodeGraph or Serena results cited, with the graph limits named. -->

## Responsibilities

<!-- Which type owns which duty. Proof: type names with paths. -->

## Entry points

<!-- Where execution or use starts (creation, registration, loading). Proof: the symbols, with paths. -->

## Lifecycles

<!-- Creation, initialisation, update, disposal of the main objects. Proof: the code path, symbol by symbol. -->

## Update and render order

<!-- The order in which the system updates and draws, and what fixes that order; name every path that draws or flushes outside that order (immediate draw, off-screen flush). Proof: the pipeline or scheduler code. Say when the order is only implied. -->

## Data flows

<!-- How data moves from source to use (asset to draw call, input to action). Proof: each step has its symbol. A diagram is allowed. -->

## Memory and ownership

<!-- Who creates, holds and disposes objects; pooling and buffer reuse. Proof: the allocation and Dispose sites. -->

## Threading

<!-- Which thread runs what, and what is shared. Proof: thread, task or lock use found in the code; write "no threading found" if none. -->

## Events

<!-- Events, callbacks and messages, and who subscribes. Proof: the declaration and subscription sites. -->

## Serialization

<!-- Formats, keys and versioning of what the system reads and writes. Proof: reader and writer code, a sample file. Link the spec, do not copy it. -->

## Asset pipeline

<!-- How assets reach the system (import, catalog, load, cache). Proof: the importer, catalog and loader code. -->

## Errors

<!-- How failures are detected and reported (exceptions, logs, defaults). Proof: the throw and log sites. -->

## Extension points

<!-- Where a contributor can add a feature (interfaces, registries, base classes). Proof: the real extension sites; none invented. -->

## Performance constraints

<!-- Hot paths, allocation rules, costs that shape the design. Proof: the code and the rules of AGENTS.md section 9.3 it follows or breaks. -->

## Patterns in use

<!-- Patterns the code really uses, named by where they appear; the duplicates listed by the review are stated here as facts, with the link to the review. Proof: type paths; no pattern named by taste. -->

## Related ADRs

<!-- ADR that bear on the system, one line each, linked. Proof: the ADR file exists; its text is never copied. -->
