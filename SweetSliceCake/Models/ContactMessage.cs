namespace SweetSliceCake.Models;

public class ContactMessage
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public DateTime SentOn { get; set; }
    public string AdminReply { get; set; } = string.Empty;
    public DateTime? RepliedOn { get; set; }
    public bool IsResolved { get; set; }
}
