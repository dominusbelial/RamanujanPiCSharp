# RamanujanPiCSharp

A C# console application that computes π (pi) to arbitrary precision using the **Chudnovsky algorithm** — a fast-converging series derived from Ramanujan-type formulas for π.

All arithmetic is performed with a custom `BigFloat` type built on top of `System.Numerics.BigInteger`, so precision is limited only by available memory and time, not by native floating-point types.

## How it works

- **`BigFloat`** — a fixed-point decimal number represented as `scaledValue * 10^(-scale)`, supporting addition, subtraction, multiplication, and division at arbitrary precision.
- **`PiCalculator.Sqrt`** — computes square roots via Newton's method, seeded from a `double` approximation and refined with `O(log precision)` iterations.
- **`PiCalculator.CalculatePi`** — implements the Chudnovsky series:

  ```
  1/π = 12 * Σ [ (-1)^k * (6k)! * (545140134k + 13591409) ] / [ (3k)! * (k!)^3 * 640320^(3k+3/2) ]
  ```

  Each additional term roughly adds **14 correct decimal digits** of precision, so relatively few terms are needed even for very high precision.

## Requirements

- [.NET SDK 10.0](https://dotnet.microsoft.com/download) or later

## Build

```bash
dotnet build
```

## Usage

Run directly with `dotnet run`, passing arguments after `--`:

```bash
dotnet run -- [terms] [-p|--precision <digits>] [-o|--output <file>]
```

Or build a release binary and run it directly:

```bash
dotnet build -c Release
./bin/Release/net10.0/RamanujanPiCSharp [terms] [-p|--precision <digits>] [-o|--output <file>]
```

### Arguments

| Argument | Description | Default |
|---|---|---|
| `terms` (positional) | Number of Chudnovsky series terms to sum. More terms = more accurate, but slower. | `100` |
| `-p`, `--precision <digits>` | Number of decimal digits to output. | `100` |
| `-o`, `--output <file>` | Write the result to a file instead of printing to the terminal. | *(none — prints to stdout)* |

### Examples

Compute π with the defaults (100 terms, 100 digits of precision):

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

> **Note:** each Chudnovsky term contributes ~14 digits of precision. To reliably get `N` digits of precision, use at least `N / 14 + 1` terms.

## Example output

```
--- Ramanujan-Chudnovsky Pi Engine ---
Target iterations: 100
Requested precision: 100 digits
Calculating...

Result:
3.1415926535897932384626433832795028841971693993751058209749445923078164062862089986280348253421170679
```
