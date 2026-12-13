using HelpDesk.Data;
using Npgsql;

namespace App02
{
    public record TicketComment(string AuthorName, string Body, DateTimeOffset CreatedAt);

    public class CommentRepository(NpgsqlDataSource db)
    {
        public Task AddAsync(int ticketId, int authorId, string body) => db.Cmd(
            "INSERT INTO comments (ticket_id, author_id, body) VALUES ($1,$2,$3)", ticketId, authorId, body).RunAsync();

        public Task<List<TicketComment>> GetByTicketAsync(int ticketId) => db.Cmd(@"SELECT e.full_name, c.body, c.created_at
            FROM comments c JOIN employees e ON e.id=c.author_id
            WHERE c.ticket_id=$1 ORDER BY c.created_at, c.id", ticketId)
            .ListAsync(r => new TicketComment(r.GetString(0), r.GetString(1), r.GetFieldValue<DateTimeOffset>(2).ToLocalTime()));
    }
}
