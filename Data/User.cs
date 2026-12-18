namespace Calculator2.Web.Data;

public class User
{
    public int Id { get; set; }
    public required string Email { get; set; }
    public required string Login { get; set; }
    public required string PasswordHash { get; set; }
    public DateTimeOffset CreatedUtc { get; set; }
}
