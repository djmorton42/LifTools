# LifTools

An application for displaying and splitting FinishLynx EVT files.

## Splitting a race

A split writes the files that FinishLynx would have written for the two races:

- `<race>-1-01.lif` for the remaining racers and `<new race>-1-01.lif` for the selected racers.
- Each line is the line from the original file. A split changes only the place, the lane in the new race, and the race number in the header of the new race (without leading zeros, as FinishLynx writes it).
- Tied places stay tied.
- UTF-8 without a byte order mark, CRLF after each line.

The selected file is moved to the `originals` subfolder, so the folder has one file per race. If that name is taken, because the race was split before, a number is added: `18B-1-01_2.lif`, `18B-1-01_3.lif`, and so on.
