using Microsoft.AspNetCore.Identity;

namespace IncidentTracker.Infrastructure.Data;

/// <summary>
/// Login account. The domain-level person is <see cref="Domain.Entities.Usuario"/>,
/// linked through <c>Usuario.IdentityUserId</c>.
/// </summary>
public class ApplicationUser : IdentityUser
{
}
