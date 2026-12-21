using Microsoft.EntityFrameworkCore;
using PersonalFinance.API.Data;
using PersonalFinance.API.Exceptions;
using PersonalFinance.API.Models.DTOs.Requests;
using PersonalFinance.API.Models.DTOs.Responses;
using PersonalFinance.API.Models.Entities;
using PersonalFinance.API.Models.Enums;
using PersonalFinance.API.Services.Interfaces;

namespace PersonalFinance.API.Services.Implementations;

public sealed class CategoryService(ApplicationDbContext db, ICurrentUser currentUser) : ICategoryService
{
    public async Task<IReadOnlyList<CategoryResponse>> GetAllAsync(
        CategoryType? type, bool includeArchived, CancellationToken cancellationToken)
    {
        // IQueryable is a query being BUILT. Each Where adds to the SQL;
        // nothing reaches the database until ToListAsync.
        var query = OwnedCategories().AsNoTracking();

        if (type is not null)
        {
            query = query.Where(c => c.Type == type);
        }

        if (!includeArchived)
        {
            query = query.Where(c => !c.IsArchived);
        }

        var categories = await query
            .OrderBy(c => c.Type)
            .ThenBy(c => c.Name)
            .ThenBy(c => c.Id)
            .ToListAsync(cancellationToken);

        return categories.ConvertAll(CategoryResponse.FromEntity);
    }

    public async Task<CategoryResponse> GetAsync(Guid id, CancellationToken cancellationToken) =>
        CategoryResponse.FromEntity(await LoadAsync(id, cancellationToken));

    public async Task<CategoryResponse> CreateAsync(CreateCategoryRequest request, CancellationToken cancellationToken)
    {
        var category = new Category
        {
            UserId = currentUser.UserId,
            Name = request.Name.Trim(),
            Type = request.Type!.Value, // the validator guarantees it is set
            Color = request.Color,
            Icon = request.Icon
        };

        db.Categories.Add(category);
        await SaveAsync(cancellationToken);

        return CategoryResponse.FromEntity(category);
    }

    public async Task<CategoryResponse> UpdateAsync(Guid id, UpdateCategoryRequest request, CancellationToken cancellationToken)
    {
        var category = await LoadAsync(id, cancellationToken);

        category.Name = request.Name.Trim();
        category.Color = request.Color;
        category.Icon = request.Icon;
        await SaveAsync(cancellationToken);

        return CategoryResponse.FromEntity(category);
    }

    public async Task SetArchivedAsync(Guid id, bool isArchived, CancellationToken cancellationToken)
    {
        var category = await LoadAsync(id, cancellationToken);
        category.IsArchived = isArchived;
        await SaveAsync(cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        db.Categories.Remove(await LoadAsync(id, cancellationToken));

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.IsForeignKeyViolation())
        {
            throw new ConflictException("This category is in use and cannot be deleted. Archive it instead.");
        }
    }

    /// <summary>The starting point of EVERY query in this class; see AccountService.</summary>
    private IQueryable<Category> OwnedCategories()
    {
        var userId = currentUser.UserId;
        return db.Categories.Where(c => c.UserId == userId);
    }

    private async Task<Category> LoadAsync(Guid id, CancellationToken cancellationToken) =>
        await OwnedCategories().SingleOrDefaultAsync(c => c.Id == id, cancellationToken)
        ?? throw new NotFoundException("Category not found.");

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            throw new ConflictException("You already have an active category of this type with this name.");
        }
    }
}
