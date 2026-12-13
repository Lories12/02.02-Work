using HelpDesk.Core;
using Npgsql;
using System;
using System.Collections.Generic;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;

namespace HelpDesk.Data
{
    public static class Db
    {
        public static NpgsqlCommand Cmd(this NpgsqlDataSource db, string sql, params object?[] args) =>
            db.CreateCommand(sql).With(args);

        public static NpgsqlCommand With(this NpgsqlCommand cmd, params object?[] args)
        {
            foreach (var a in args) cmd.Parameters.Add(new NpgsqlParameter { Value = a ?? DBNull.Value });
            return cmd;
        }

        public static async Task<List<T>> ListAsync<T>(this NpgsqlCommand cmd, Func<NpgsqlDataReader, T> map)
        {
            await using var _ = cmd;
            await using var r = await cmd.ExecuteReaderAsync();
            var list = new List<T>();
            while (await r.ReadAsync()) list.Add(map(r));
            return list;
        }

        public static async Task RunAsync(this NpgsqlCommand cmd)
        {
            await using var _ = cmd;
            await cmd.ExecuteNonQueryAsync();
        }
    }

    public class TicketRepository(NpgsqlDataSource db) : ITicketRepository
    {
        public async Task<List<Ticket>> GetAllAsync()
        {
            var history = await db.Cmd("SELECT ticket_id, from_status, to_status, changed_at, changed_by FROM ticket_status_history ORDER BY changed_at, id")
                .ListAsync(r => new StatusHistory(r.GetInt32(0), Enum.Parse<Status>(r.GetString(1)),
                    Enum.Parse<Status>(r.GetString(2)), r.GetFieldValue<DateTimeOffset>(3), r.GetInt32(4)));
            var lookup = history.ToLookup(h => h.TicketId);

            return await db.Cmd(@"SELECT t.id, t.author_id, t.equipment_id, t.title, t.description, t.priority, t.status,
                t.created_at, t.assignee_id, e.full_name
                FROM tickets t LEFT JOIN employees e ON e.id = t.assignee_id ORDER BY t.id DESC")
                .ListAsync(r => new Ticket
                {
                    Id = r.GetInt32(0),
                    AuthorId = r.GetInt32(1),
                    EquipmentId = r.GetInt32(2),
                    Title = r.GetString(3),
                    Description = r.GetString(4),
                    Priority = Enum.Parse<Priority>(r.GetString(5)),
                    Status = Enum.Parse<Status>(r.GetString(6)),
                    CreatedAt = r.GetFieldValue<DateTimeOffset>(7).ToLocalTime(),
                    AssigneeId = r.IsDBNull(8) ? null : r.GetInt32(8),
                    AssigneeName = r.IsDBNull(9) ? null : r.GetString(9),
                    StatusHistory = lookup[r.GetInt32(0)].ToList()
                });
        }

        public async Task<Ticket?> GetByIdAsync(int id) => (await GetAllAsync()).FirstOrDefault(t => t.Id == id);

        public async Task<int> CreateAsync(Ticket t)
        {
            await using var cmd = db.Cmd(@"INSERT INTO tickets (author_id, equipment_id, title, description, priority, status, created_at, assignee_id)
            VALUES ($1,$2,$3,$4,$5,$6,$7,$8) RETURNING id",
                t.AuthorId, t.EquipmentId, t.Title, t.Description, t.Priority.ToString(), t.Status.ToString(),
                t.CreatedAt.ToUniversalTime(), t.AssigneeId);
            return t.Id = (int)(await cmd.ExecuteScalarAsync())!;
        }

        public Task UpdateAsync(Ticket t) => db.Cmd(
            "UPDATE tickets SET author_id=$1, equipment_id=$2, title=$3, description=$4, priority=$5, assignee_id=$6 WHERE id=$7",
            t.AuthorId, t.EquipmentId, t.Title, t.Description, t.Priority.ToString(), t.AssigneeId, t.Id).RunAsync();

        public async Task ChangeStatusAsync(StatusHistory h)
        {
            await using var con = await db.OpenConnectionAsync();
            await using var tx = await con.BeginTransactionAsync();
            await new NpgsqlCommand("UPDATE tickets SET status=$1 WHERE id=$2", con, tx)
                .With(h.ToStatus.ToString(), h.TicketId).RunAsync();
            await new NpgsqlCommand("INSERT INTO ticket_status_history (ticket_id, from_status, to_status, changed_at, changed_by) VALUES ($1,$2,$3,$4,$5)", con, tx)
                .With(h.TicketId, h.FromStatus.ToString(), h.ToStatus.ToString(), h.ChangedAt.ToUniversalTime(), h.ChangedBy).RunAsync();
            await tx.CommitAsync();
        }
    }

    public class EmployeeRepository(NpgsqlDataSource db) : IEmployeeRepository
    {
        public Task<List<Employee>> GetAllAsync() => db.Cmd(@"SELECT e.id, e.full_name, e.role_id, e.subdivision_id, r.name, s.name
        FROM employees e JOIN roles r ON r.id=e.role_id JOIN subdivisions s ON s.id=e.subdivision_id
        WHERE NOT e.is_deleted ORDER BY e.full_name")
            .ListAsync(r => new Employee(r.GetInt32(0), r.GetString(1), r.GetInt32(2), r.GetInt32(3), r.GetString(4), r.GetString(5)));

        public Task AddAsync(Employee e) => db.Cmd("INSERT INTO employees (full_name, role_id, subdivision_id) VALUES ($1,$2,$3)",
            e.FullName, e.RoleId, e.SubdivisionId).RunAsync();

        public async Task<bool> HasOpenTicketsAsync(int id)
        {
            await using var cmd = db.Cmd("SELECT EXISTS(SELECT 1 FROM tickets WHERE assignee_id=$1 AND status NOT IN ('Closed','Cancelled'))", id);
            return (bool)(await cmd.ExecuteScalarAsync())!;
        }

        public async Task SoftDeleteAsync(int id)
        {
            await using var con = await db.OpenConnectionAsync();
            await using var tx = await con.BeginTransactionAsync();
            await new NpgsqlCommand(@"UPDATE employees SET is_deleted=true WHERE id=$1 AND NOT EXISTS
            (SELECT 1 FROM tickets WHERE assignee_id=$1 AND status NOT IN ('Closed','Cancelled'))", con, tx).With(id).RunAsync();
            await tx.CommitAsync();
        }

        public Task<List<Named>> GetRolesAsync() => db.Cmd("SELECT id, name FROM roles ORDER BY name")
            .ListAsync(r => new Named(r.GetInt32(0), r.GetString(1)));
        public Task<List<Named>> GetSubdivisionsAsync() => db.Cmd("SELECT id, name FROM subdivisions ORDER BY name")
            .ListAsync(r => new Named(r.GetInt32(0), r.GetString(1)));
    }

    public class EquipmentRepository(NpgsqlDataSource db) : IEquipmentRepository
    {
        public Task<List<Equipment>> GetAllAsync() => db.Cmd(@"SELECT q.id, q.inventory_number, q.name, q.subdivision_id, s.name
        FROM equipment q JOIN subdivisions s ON s.id=q.subdivision_id WHERE NOT q.is_deleted ORDER BY q.name")
            .ListAsync(r => new Equipment(r.GetInt32(0), r.GetString(1), r.GetString(2), r.GetInt32(3), r.GetString(4)));

        public async Task<Equipment?> GetByIdAsync(int id) => (await db.Cmd(@"SELECT q.id, q.inventory_number, q.name, q.subdivision_id, s.name
        FROM equipment q JOIN subdivisions s ON s.id=q.subdivision_id WHERE q.id=$1", id)
            .ListAsync(r => new Equipment(r.GetInt32(0), r.GetString(1), r.GetString(2), r.GetInt32(3), r.GetString(4))))
            .FirstOrDefault();

        public Task AddAsync(Equipment q) => db.Cmd("INSERT INTO equipment (inventory_number, name, subdivision_id) VALUES ($1,$2,$3)",
            q.InventoryNumber, q.Name, q.SubdivisionId).RunAsync();

        public Task SoftDeleteAsync(int id) => db.Cmd("UPDATE equipment SET is_deleted=true WHERE id=$1", id).RunAsync();
    }
}
