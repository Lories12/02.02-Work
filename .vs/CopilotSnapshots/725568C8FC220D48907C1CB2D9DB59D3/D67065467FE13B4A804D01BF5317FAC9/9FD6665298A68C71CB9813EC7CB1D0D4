using HelpDesk.Data;
using Npgsql;

namespace App02
{
    public class CommentRepository(NpgsqlDataSource db)
    {
        public Task AddAsync(int ticketId, int authorId, string body) => db.Cmd(
            "INSERT INTO comments (ticket_id, author_id, body) VALUES ($1,$2,$3)", ticketId, authorId, body).RunAsync();
    }
}
