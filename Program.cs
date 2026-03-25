using System.Globalization;
using System.Text.Json;

namespace ExpenseTracker;

internal static class Program
{
    private static int Main(string[] args)
    {
        var repository = new ExpenseRepository();

        try
        {
            return Run(args, repository);
        }
        catch (JsonException)
        {
            Console.Error.WriteLine("Unable to read expenses.json because it is not valid JSON.");
            Console.Error.WriteLine("Fix the file contents or delete it so the app can recreate it.");
            return 1;
        }
        catch (IOException ex)
        {
            Console.Error.WriteLine($"A file system error occurred: {ex.Message}");
            return 1;
        }
    }

    private static int Run(string[] args, ExpenseRepository repository)
    {
        if (args.Length == 0)
        {
            return PrintUsage("A command is required.");
        }

        var command = args[0].Trim().ToLowerInvariant();
        var optionArgs = args.Skip(1).ToArray();

        if (!TryParseOptions(optionArgs, out var options, out var optionError))
        {
            return PrintUsage(optionError);
        }

        return command switch
        {
            "add" => AddExpense(options, repository),
            "update" => UpdateExpense(options, repository),
            "delete" => DeleteExpense(options, repository),
            "list" => ListExpenses(options, repository),
            "summary" => ShowSummary(options, repository),
            "help" or "--help" or "-h" => PrintUsage(),
            _ => PrintUsage($"Unknown command '{args[0]}'.")
        };
    }

    private static int AddExpense(Dictionary<string, string> options, ExpenseRepository repository)
    {
        if (!TryGetRequiredOption(options, "description", out var description))
        {
            return PrintError("The add command requires --description.");
        }

        if (!TryGetPositiveAmount(options, out var amount))
        {
            return PrintError("The add command requires a positive --amount.");
        }

        if (options.Count != 2)
        {
            return PrintUsage("The add command only accepts --description and --amount.");
        }

        var expense = repository.Add(description, amount);
        Console.WriteLine($"Expense added successfully (ID: {expense.Id})");
        return 0;
    }

    private static int UpdateExpense(Dictionary<string, string> options, ExpenseRepository repository)
    {
        if (!TryGetId(options, out var id))
        {
            return PrintError("The update command requires a valid --id.");
        }

        var hasDescription = TryGetOptionalText(options, "description", out var description);
        var hasAmount = TryGetOptionalAmount(options, out var amount, out var amountError);

        if (amountError is not null)
        {
            return PrintError(amountError);
        }

        if (!hasDescription && !hasAmount)
        {
            return PrintError("The update command requires --description, --amount, or both.");
        }

        foreach (var key in options.Keys)
        {
            if (key is not ("id" or "description" or "amount"))
            {
                return PrintUsage("The update command only accepts --id, --description, and --amount.");
            }
        }

        var updatedExpense = repository.Update(id, description, amount);
        if (updatedExpense is null)
        {
            return PrintError($"Expense with ID {id} was not found.");
        }

        Console.WriteLine("Expense updated successfully");
        return 0;
    }

    private static int DeleteExpense(Dictionary<string, string> options, ExpenseRepository repository)
    {
        if (!TryGetId(options, out var id))
        {
            return PrintError("The delete command requires a valid --id.");
        }

        if (options.Count != 1)
        {
            return PrintUsage("The delete command only accepts --id.");
        }

        if (!repository.Delete(id))
        {
            return PrintError($"Expense with ID {id} was not found.");
        }

        Console.WriteLine("Expense deleted successfully");
        return 0;
    }

    private static int ListExpenses(Dictionary<string, string> options, ExpenseRepository repository)
    {
        if (options.Count != 0)
        {
            return PrintUsage("The list command does not accept any options.");
        }

        var expenses = repository.GetAll().OrderBy(expense => expense.Id).ToList();
        if (expenses.Count == 0)
        {
            Console.WriteLine("No expenses found.");
            return 0;
        }

        var descriptionWidth = Math.Min(
            40,
            Math.Max("Description".Length, expenses.Max(expense => expense.Description.Length)));

        Console.WriteLine(
            $"{Pad("ID", 4)}{Pad("Date", 12)}{Pad("Description", descriptionWidth + 2)}Amount");

        foreach (var expense in expenses)
        {
            Console.WriteLine(
                $"{Pad(expense.Id.ToString(CultureInfo.InvariantCulture), 4)}" +
                $"{Pad(expense.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), 12)}" +
                $"{Pad(Truncate(expense.Description, descriptionWidth), descriptionWidth + 2)}" +
                $"{FormatCurrency(expense.Amount)}");
        }

        return 0;
    }

    private static int ShowSummary(Dictionary<string, string> options, ExpenseRepository repository)
    {
        var expenses = repository.GetAll();

        if (options.Count == 0)
        {
            var total = expenses.Sum(expense => expense.Amount);
            Console.WriteLine($"Total expenses: {FormatCurrency(total)}");
            return 0;
        }

        if (options.Count != 1 || !options.TryGetValue("month", out var rawMonth))
        {
            return PrintUsage("The summary command only accepts an optional --month.");
        }

        if (!int.TryParse(rawMonth, out var month) || month is < 1 or > 12)
        {
            return PrintError("Month must be a number from 1 to 12.");
        }

        var currentYear = DateTime.Now.Year;
        var monthlyTotal = expenses
            .Where(expense => expense.Date.Year == currentYear && expense.Date.Month == month)
            .Sum(expense => expense.Amount);

        var monthName = CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(month);
        Console.WriteLine($"Total expenses for {monthName}: {FormatCurrency(monthlyTotal)}");
        return 0;
    }

    private static bool TryParseOptions(
        IReadOnlyList<string> args,
        out Dictionary<string, string> options,
        out string? error)
    {
        options = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        error = null;

        for (var index = 0; index < args.Count; index++)
        {
            var token = args[index];
            if (!token.StartsWith("--", StringComparison.Ordinal))
            {
                error = $"Unexpected argument '{token}'.";
                return false;
            }

            if (index + 1 >= args.Count || args[index + 1].StartsWith("--", StringComparison.Ordinal))
            {
                error = $"Missing value for option '{token}'.";
                return false;
            }

            var key = token[2..];
            if (options.ContainsKey(key))
            {
                error = $"Duplicate option '{token}'.";
                return false;
            }

            options[key] = args[index + 1];
            index++;
        }

        return true;
    }

    private static bool TryGetRequiredOption(
        IReadOnlyDictionary<string, string> options,
        string key,
        out string value)
    {
        value = string.Empty;

        if (!options.TryGetValue(key, out var rawValue))
        {
            return false;
        }

        value = rawValue.Trim();
        return !string.IsNullOrWhiteSpace(value);
    }

    private static bool TryGetOptionalText(
        IReadOnlyDictionary<string, string> options,
        string key,
        out string? value)
    {
        value = null;

        if (!options.TryGetValue(key, out var rawValue))
        {
            return false;
        }

        value = rawValue.Trim();
        if (string.IsNullOrWhiteSpace(value))
        {
            value = null;
            return false;
        }

        return true;
    }

    private static bool TryGetPositiveAmount(
        IReadOnlyDictionary<string, string> options,
        out decimal amount)
    {
        amount = 0;

        if (!options.TryGetValue("amount", out var rawAmount))
        {
            return false;
        }

        return decimal.TryParse(rawAmount, NumberStyles.Number, CultureInfo.InvariantCulture, out amount) &&
               amount > 0;
    }

    private static bool TryGetOptionalAmount(
        IReadOnlyDictionary<string, string> options,
        out decimal? amount,
        out string? error)
    {
        amount = null;
        error = null;

        if (!options.TryGetValue("amount", out var rawAmount))
        {
            return false;
        }

        if (!decimal.TryParse(rawAmount, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsedAmount) ||
            parsedAmount <= 0)
        {
            error = "Amount must be a positive number.";
            return false;
        }

        amount = parsedAmount;
        return true;
    }

    private static bool TryGetId(IReadOnlyDictionary<string, string> options, out int id)
    {
        id = 0;

        return options.TryGetValue("id", out var rawId) &&
               int.TryParse(rawId, out id) &&
               id > 0;
    }

    private static string FormatCurrency(decimal amount)
    {
        return $"${amount:0.##}";
    }

    private static string Pad(string value, int width)
    {
        return value.PadRight(width);
    }

    private static string Truncate(string value, int maxLength)
    {
        if (value.Length <= maxLength)
        {
            return value;
        }

        return maxLength <= 3
            ? value[..maxLength]
            : $"{value[..(maxLength - 3)]}...";
    }

    private static int PrintUsage(string? error = null)
    {
        if (!string.IsNullOrWhiteSpace(error))
        {
            Console.Error.WriteLine(error);
            Console.Error.WriteLine();
        }

        Console.WriteLine("Usage:");
        Console.WriteLine("  expense-tracker add --description \"Lunch\" --amount 20");
        Console.WriteLine("  expense-tracker update --id 1 [--description \"Dinner\"] [--amount 25]");
        Console.WriteLine("  expense-tracker delete --id 1");
        Console.WriteLine("  expense-tracker list");
        Console.WriteLine("  expense-tracker summary [--month 8]");
        Console.WriteLine("  expense-tracker help");
        Console.WriteLine();
        Console.WriteLine("Example:");
        Console.WriteLine("  dotnet run --project ExpenseTracker/ExpenseTracker.csproj -- add --description \"Lunch\" --amount 20");

        return error is null ? 0 : 1;
    }

    private static int PrintError(string message)
    {
        Console.Error.WriteLine(message);
        return 1;
    }
}

internal sealed class ExpenseItem
{
    public int Id { get; set; }

    public DateOnly Date { get; set; }

    public string Description { get; set; } = string.Empty;

    public decimal Amount { get; set; }
}

internal sealed class ExpenseRepository
{
    private readonly string _filePath;

    private readonly JsonSerializerOptions _serializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    public ExpenseRepository(string? filePath = null)
    {
        _filePath = filePath ?? Path.Combine(Directory.GetCurrentDirectory(), "expenses.json");
    }

    public IReadOnlyList<ExpenseItem> GetAll()
    {
        return LoadExpenses();
    }

    public ExpenseItem Add(string description, decimal amount)
    {
        var expenses = LoadExpenses();

        var expense = new ExpenseItem
        {
            Id = expenses.Count == 0 ? 1 : expenses.Max(existingExpense => existingExpense.Id) + 1,
            Date = DateOnly.FromDateTime(DateTime.Now),
            Description = description,
            Amount = amount
        };

        expenses.Add(expense);
        SaveExpenses(expenses);
        return expense;
    }

    public ExpenseItem? Update(int id, string? description, decimal? amount)
    {
        var expenses = LoadExpenses();
        var expense = expenses.FirstOrDefault(existingExpense => existingExpense.Id == id);

        if (expense is null)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(description))
        {
            expense.Description = description;
        }

        if (amount.HasValue)
        {
            expense.Amount = amount.Value;
        }

        SaveExpenses(expenses);
        return expense;
    }

    public bool Delete(int id)
    {
        var expenses = LoadExpenses();
        var removedCount = expenses.RemoveAll(existingExpense => existingExpense.Id == id);

        if (removedCount == 0)
        {
            return false;
        }

        SaveExpenses(expenses);
        return true;
    }

    private List<ExpenseItem> LoadExpenses()
    {
        EnsureStorageExists();

        var json = File.ReadAllText(_filePath);
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        return JsonSerializer.Deserialize<List<ExpenseItem>>(json, _serializerOptions) ?? [];
    }

    private void SaveExpenses(List<ExpenseItem> expenses)
    {
        EnsureStorageExists();
        var json = JsonSerializer.Serialize(expenses, _serializerOptions);
        File.WriteAllText(_filePath, json);
    }

    private void EnsureStorageExists()
    {
        if (!File.Exists(_filePath))
        {
            File.WriteAllText(_filePath, "[]");
        }
    }
}
