# ADR-0521: The comparison of two measured periods gives no verdict

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: `openspec/changes/add-debug-measurements/design.md` (D4), after the review of this change

## Context

`perf.comparison` called a difference real, then observed, when the 95% intervals of the medians of two periods did not
touch. Measured on a shared machine, two periods of identical settings were called different 39 times out of 40 on the debug
tools demo and 6 times out of 8 on a light scene: the frames of a period are not independent, and the median of a whole period
moves from one period to the next by as much as a real change (up to 0.98 ms on 6.4 ms, and from 0.22 to 0.53 ms on the light
scene). A rule over two periods cannot see that variation.

## Decision

- The tool gives, for A and for B, the number of frames, the median, the quartiles and the 95th percentile; then the observed
  difference of the medians, in all and by step. It says nothing of its meaning.
- The reader repeats the comparison in both orders, A then B and B then A, on a quiet machine.

## Consequences

- No difference is hidden, and none is presented as established.
- Set aside: a minimum difference to announce (it hides small real changes), and a third measure back on A (it changes how the
  tool is used, and the measured variation does not grow steadily, so it would not settle either).
