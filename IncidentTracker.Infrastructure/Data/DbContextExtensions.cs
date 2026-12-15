using Microsoft.EntityFrameworkCore;

namespace IncidentTracker.Infrastructure.Data;

internal static class DbContextExtensions
{
    /// <summary>
    /// Re-attaches an entity loaded elsewhere and saves changes to THAT entity only.
    /// <list type="bullet">
    /// <item>The entity itself is marked modified.</item>
    /// <item>Related entities it carries that already exist (key set: the creator, the assignee, the catalog
    /// entry, old history entries...) are left alone. <c>DbSet.Update</c> would mark them modified and overwrite
    /// those rows with stale values, and <c>Attach</c> throws when two detached copies of the same row meet.</item>
    /// <item>Related entities with no key yet (new history entries) are inserted.</item>
    /// </list>
    /// A new child whose key is set by hand (e.g. a join row) is not picked up; add those through the repository's Create.
    /// </summary>
    public static void Reanexar<T>(this DbContext db, T entity) where T : class
    {
        db.ChangeTracker.TrackGraph(entity, node =>
        {
            var entry = node.Entry;
            if (ReferenceEquals(entry.Entity, entity))
                entry.State = EntityState.Modified;
            else if (!entry.IsKeySet)
                entry.State = EntityState.Added;
            // otherwise: an existing row we only reference; staying detached also stops the traversal there.
        });
    }
}
