namespace Calculator2.Web.Data;

/// <summary>
/// Связка «пользователь — роль» (таблица UserRoles, M:N).
/// Составной первичный ключ (UserId, RoleId); неключевых атрибутов нет — 3НФ.
/// </summary>
public class UserRole
{
    public int UserId { get; set; }
    public int RoleId { get; set; }
}
