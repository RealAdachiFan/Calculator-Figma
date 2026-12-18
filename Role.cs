namespace Calculator2.Web.Data;

/// <summary>
/// Роль пользователя (таблица Roles): public / user / admin.
/// </summary>
public class Role
{
    public int Id { get; set; }

    /// <summary>Имя роли (уникальное).</summary>
    public required string Name { get; set; }
}
