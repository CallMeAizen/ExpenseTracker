# Expense Tracker CLI

A simple C# command-line application built as an implementation of the [Expense Tracker project from roadmap.sh](https://roadmap.sh/projects/expense-tracker).

## Requirements

- .NET SDK 10.0 or later

## Build

From the repository root:

```bash
dotnet build ExpenseTracker/ExpenseTracker.csproj
```

## Run

```bash
dotnet run --project ExpenseTracker/ExpenseTracker.csproj -- <command>
```

Examples:

```bash
dotnet run --project ExpenseTracker/ExpenseTracker.csproj -- add --description "Lunch" --amount 20
dotnet run --project ExpenseTracker/ExpenseTracker.csproj -- list
dotnet run --project ExpenseTracker/ExpenseTracker.csproj -- summary
dotnet run --project ExpenseTracker/ExpenseTracker.csproj -- summary --month 8
dotnet run --project ExpenseTracker/ExpenseTracker.csproj -- update --id 1 --amount 25
dotnet run --project ExpenseTracker/ExpenseTracker.csproj -- delete --id 1
```

## Commands

```text
add --description "<text>" --amount <number>
update --id <number> [--description "<text>"] [--amount <number>]
delete --id <number>
list
summary [--month <1-12>]
help
```

## Notes

- Expenses are stored in `expenses.json` in the current working directory.
- No external libraries are used.
- The app validates invalid IDs, months, and negative amounts.
