using Microsoft.EntityFrameworkCore;
using PersonalFinance.API.Data;
using PersonalFinance.API.Exceptions;
using PersonalFinance.API.Models.DTOs.Requests;
using PersonalFinance.API.Models.DTOs.Responses;
using PersonalFinance.API.Models.Entities;
using PersonalFinance.API.Models.Enums;
using PersonalFinance.API.Services.Interfaces;

namespace PersonalFinance.API.Services.Implementations;

public sealed class BudgetService(ApplicationDbContext db, ICurrentUser currentUser) : IBudgetService
{
    public async Task<IReadOnlyList<BudgetResponse>> GetAllAsync(BudgetQuery query, CancellationToken cancellationToken)
    {
        var budgets = OwnedBudgets();

        if (query.Year is { } year)
        {
            var first = new DateOnly(year, query.Month ?? 1, 1);
            var last = new DateOnly(year, query.Month ?? 12, 1);
            budgets = budgets.Where(b => b.PeriodStart >= first && b.PeriodStart <= last);
        }

        return await WithSpendingAsync(budgets, cancellationToken);
    }

    public async Task<BudgetResponse> GetAsync(Guid id, CancellationToken cancellationToken) =>
        (await WithSpendingAsync(OwnedBudgets().Where(b => b.Id == id), cancellationToken)).SingleOrDefault()
        ?? throw BudgetNotFound();

    public async Task<BudgetResponse> CreateAsync(CreateBudgetRequest request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        var category = await db.Categories.AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == request.CategoryId && c.UserId == userId, cancellationToken)
            ?? throw new NotFoundException("Category not found.");

        if (category.Type != CategoryType.Expense)
        {
            throw new BadRequestException("Budgets are only for expense categories.");
        }

        if (category.IsArchived)
        {
            throw new BadRequestException("This category is archived. Unarchive it to budget for it.");
        }

        var budget = new Budget
        {
            UserId = userId,
            CategoryId = category.Id,
            PeriodStart = new DateOnly(request.Year, request.Month, 1),
            Amount = request.Amount,
            Currency = request.Currency
        };

        db.Budgets.Add(budget);
        await SaveAsync(cancellationToken);

        return await GetAsync(budget.Id, cancellationToken);
    }

    public async Task<BudgetResponse> UpdateAsync(Guid id, UpdateBudgetRequest request, CancellationToken cancellationToken)
    {
        var budget = await LoadAsync(id, cancellationToken);

        budget.Amount = request.Amount;
        budget.Currency = request.Currency;
        await SaveAsync(cancellationToken);

        return await GetAsync(id, cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        db.Budgets.Remove(await LoadAsync(id, cancellationToken));
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<CopyBudgetsResponse> CopyAsync(CopyBudgetsRequest request, CancellationToken cancellationToken)
    {
        var from = new DateOnly(request.FromYear, request.FromMonth, 1);
        var to = new DateOnly(request.ToYear, request.ToMonth, 1);

        var source = await OwnedBudgets().AsNoTracking()
            .Include(b => b.Category)
            .Where(b => b.PeriodStart == from)
            .ToListAsync(cancellationToken);
        if (source.Count == 0)
        {
            throw new NotFoundException("There are no budgets in the month you want to copy from.");
        }

        // Never overwrite: a budget the user already set for the target month wins.
        var alreadyBudgeted = await OwnedBudgets()
            .Where(b => b.PeriodStart == to)
            .Select(b => b.CategoryId)
            .ToHashSetAsync(cancellationToken);

        var copies = source
            .Where(b => !b.Category.IsArchived && !alreadyBudgeted.Contains(b.CategoryId))
            .Select(b => new Budget
            {
                UserId = b.UserId,
                CategoryId = b.CategoryId,
                PeriodStart = to,
                Amount = b.Amount,
                Currency = b.Currency
            })
            .ToList();

        db.Budgets.AddRange(copies);
        await SaveAsync(cancellationToken);

        var ids = copies.ConvertAll(b => b.Id);
        var created = await WithSpendingAsync(OwnedBudgets().Where(b => ids.Contains(b.Id)), cancellationToken);
        return new CopyBudgetsResponse(created, source.Count - copies.Count);
    }

    /// <summary>The starting point of EVERY query in this class; see AccountService.</summary>
    private IQueryable<Budget> OwnedBudgets()
    {
        var userId = currentUser.UserId;
        return db.Budgets.Where(b => b.UserId == userId);
    }

    /// <summary>
    /// Adds up the spending of each budget in the same SQL query that loads it. Nothing is stored,
    /// so transactions added, edited or deleted later are always included. Transfers cannot
    /// count: they have no category and are not of type Expense.
    /// </summary>
    private async Task<IReadOnlyList<BudgetResponse>> WithSpendingAsync(
        IQueryable<Budget> budgets, CancellationToken cancellationToken)
    {
        var rows = await budgets
            .OrderBy(b => b.PeriodStart)
            .ThenBy(b => b.Category.Name)
            .ThenBy(b => b.Id)
            .Select(b => new
            {
                b.Id,
                b.CategoryId,
                CategoryName = b.Category.Name,
                b.PeriodStart,
                b.Amount,
                b.Currency,
                Spent = db.Transactions
                    .Where(t => t.UserId == b.UserId
                        && t.CategoryId == b.CategoryId
                        && t.Type == TransactionType.Expense
                        && t.Currency == b.Currency
                        && t.TransactionDate >= b.PeriodStart
                        && t.TransactionDate < b.PeriodStart.AddMonths(1))
                    .Sum(t => t.Amount)
            })
            .ToListAsync(cancellationToken);

        return rows.ConvertAll(r => BudgetResponse.Create(
            r.Id, r.CategoryId, r.CategoryName, r.PeriodStart, r.Amount, r.Currency, r.Spent));
    }

    private async Task<Budget> LoadAsync(Guid id, CancellationToken cancellationToken) =>
        await OwnedBudgets().SingleOrDefaultAsync(b => b.Id == id, cancellationToken) ?? throw BudgetNotFound();

    private static NotFoundException BudgetNotFound() => new("Budget not found.");

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            throw new ConflictException("This category already has a budget for that month.");
        }
    }
}
