<!-- Template. Copy it, replace every <placeholder>, delete every HTML comment.
     Keep one section per heading, in this order, none added and none removed.
     A section that does not apply to the system stays, with the single line "Not applicable: <reason>".
     Common rules are in ../SKILL.md. Audience: developers who make a game.
-->

# <System name>

> **Status:** <Implemented | Partial | Design only>
> **Verified against:** `<short sha of HEAD at verification time>`
> **Verification:** <code, build, tests, demo, editor, manual check missing: only what was really done>
> **Summary:** <one or two sentences: what the document covers>
> **Code:** <paths and symbols>

<!-- PSX imitation (only when established, never when only suspected). One line under the summary of the section concerned:
     > **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (<which one>). See [the review](../audits/retrodoc-review-<slug>.md). -->

<!-- Limitation that comes from a review audit: write it as a plain statement, then the link, for example:
     "<Behaviour> does not <expected>: <fact seen in the code>. See [the review](../audits/retrodoc-review-<slug>.md)." -->

## Objective

<!-- What the system is for, in a few lines. Proof: the code and the spec, if any, linked and not copied. -->

## Concepts

<!-- The ideas a reader needs before using it (terms, data model). Proof: the types and assets named with their paths. -->

## Features

<!-- What the system does today, as a list. Proof: each item is seen in the code; nothing planned. -->

## Prerequisites

<!-- What must exist before use (project setup, assets, other systems). Proof: project files, loaders or catalog entries read. -->

## Configuration

<!-- Serialized keys, options and defaults, with the file format shown. Proof: the reader or serializer code and a sample asset. -->

## Required components

<!-- Components and entities the system needs, and how they relate (root or child, and what a parent does with its children). Proof: the component classes and a world file that uses them. -->

## Visible lifecycle

<!-- What the user sees from load to unload: order of creation, update and draw as far as it matters for usage. Proof: the code path; deeper internals go to the architecture document. -->

## C# usage

<!-- How to use the system from code, with the namespaces. Proof: every snippet comes from the code, a demo or a test, and its origin is cited. -->

## Verified examples

<!-- Examples that were checked. Proof: path and symbol of the demo, sample or test, and the command or step that ran it; say what ran, and what was only compiled or only read. -->

## Editor integration

<!-- Where the system shows in the editor (panel, inspector, asset type), with a link to the editor guide. Proof: real labels and the editor code that exposes them. -->

## Constraints

<!-- Rules the user must respect (units, ordering, thread, serialized formats). Proof: the code that enforces them or the spec that states them. -->

## Limitations

<!-- What does not work or is not covered, unverified points, defects found by the review that touch the documented behaviour. Proof: code markers, review audit link, or the question left open. -->

## Performance

<!-- Costs the user can influence and hot-path rules that apply. Proof: code read or a measure; no figure without its source. -->

## Common errors

<!-- Mistakes a user can make that the code shows (exceptions, logged warnings, silent defaults). Proof: the throwing or logging site. -->

## Links

<!-- Tutorials, architecture document, spec, ADR, linked pages of the system. Proof: relative links that resolve; no path of a document that does not exist. -->
