# RamanujanPiCSharp

A C# console application that computes π (pi) to arbitrary precision using the **Chudnovsky algorithm** — a fast-converging series derived from Ramanujan-type formulas for π.

The series is summed in exact integers (`System.Numerics.BigInteger`); a small `BigFloat` type holds the fixed-point result, so precision is limited only by available memory and time, up to an enforced maximum of 10,000,000 decimals.

## How it works

- **`BigFloat`** — a fixed-point decimal number represented as `scaledValue * 10^(-scale)`, supporting addition, subtraction, multiplication, and division at arbitrary precision. Integer division truncates toward zero; `DivideRounded` rounds once, half away from zero. The program itself needs only the result and its conversion to text (split in halves, because the built-in one takes quadratic time); the arithmetic and `Sqrt` are there for use as a library.
- **`PiCalculator.Sqrt`** — computes square roots with integer Newton iteration entirely in `BigInteger` fixed point: no `double`/`long` seed (so tiny and huge inputs are exact), a convergence test instead of a fixed iteration count, and a working precision that doubles each round.
- **`PiCalculator.CalculatePi`** — implements the Chudnovsky series:

  ```
  1/π = 12 * Σ [ (-1)^k * (6k)! * (545140134k + 13591409) ] / [ (3k)! * (k!)^3 * 640320^(3k+3/2) ]
  ```

  The terms are summed with binary splitting in exact integer arithmetic and divided once at the end; the top levels of the recursion run in parallel and the result is deterministic. Each term adds roughly **14.18 correct decimal digits**, and the term count is derived from the requested precision rather than trusted blindly.

## Requirements

- [.NET SDK 10.0](https://dotnet.microsoft.com/download) or later

## Build

```bash
dotnet build
```

## Usage

Run directly with `dotnet run`, passing arguments after `--`:

```bash
dotnet run -- [terms] [-p|--precision <digits>] [-o|--output <file>] [--help]
```

Or build a release binary and run it directly:

```bash
dotnet build -c Release
./bin/Release/net10.0/RamanujanPiCSharp [terms] [-p|--precision <digits>] [-o|--output <file>]
```

### Arguments

| Argument | Description | Default |
|---|---|---|
| `terms` (positional) | Requested number of Chudnovsky series terms. The actual count is derived from the precision: a count you give that is too small is raised (with a warning on stderr) and excess terms are trimmed. | `100` |
| `-p`, `--precision <digits>` | Number of decimals to print, correctly rounded. Allowed range: 1 to 10,000,000. | `100` |
| `-o`, `--output <file>` | Write the result to a file instead of printing to the terminal. The path is validated before the computation starts. An existing file is replaced only once the new one is complete. | *(none — prints to stdout)* |
| `-h`, `--help` | Print usage and exit. | |

Unknown options, malformed numbers, a missing option value, or a non-positive term count are usage errors.

### Examples

Compute π with the defaults (100 requested terms, 100 decimals of precision):

```bash
dotnet run
```

Compute π to 1000 digits of precision using 100 terms:

```bash
dotnet run -- 100 -p 1000
```

Compute π and write the result to a file:

```bash
dotnet run -- 100 -p 1000 -o pi.txt
```

Show the usage text:

```bash
dotnet run -- --help
```

> **Note:** each Chudnovsky term contributes ~14.18 digits of precision. The program enforces this: it derives the number of terms from `-p`, raises a term count that is too small (printing the numbers on stderr) and trims pointless excess terms. The printed digits are therefore always fully correct.

## Rounding

The requested digits of π are correctly rounded, not truncated: the computation carries 30 guard digits and rounds exactly once at the end, **half away from zero** (so `-p 50` prints `…39937511`, where the 51st decimal is 5). This matches `ROUND_HALF_UP` in Python's `decimal` (whose default is `ROUND_HALF_EVEN`).

## Exit codes

| Code | Meaning |
|---|---|
| `0` | Success. |
| `1` | Runtime or I/O error (including an unusable output path). |
| `2` | Usage error: unknown option, malformed number, invalid precision or term count, missing option value, or `-o` followed by another option. |

## Tests

```bash
dotnet test RamanujanPiCSharp.slnx
```

The xUnit project `tests/RamanujanPiCSharp.Tests` covers golden π digits (including the correctly rounded last digit), the parallel splitting at 20,000 decimals, term auto-raising/trimming, long numbers as text, `Sqrt` on tiny, huge and long inputs, `Divide` rounding and sign cases, CLI parsing/exit codes and how the output file is replaced.

## Example output

```
--- Ramanujan-Chudnovsky Pi Engine ---
Terms: 11
Requested precision: 100 decimals
Calculating...

Result:
3.1415926535897932384626433832795028841971693993751058209749445923078164062862089986280348253421170680
```
