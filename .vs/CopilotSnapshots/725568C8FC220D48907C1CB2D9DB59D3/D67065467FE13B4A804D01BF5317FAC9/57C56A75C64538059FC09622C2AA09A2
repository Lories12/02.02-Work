using HelpDesk.Core;

namespace HelpDesk.Tests.Unit;

public class FakeTicketRepository : ITicketRepository
{
    public List<Ticket> Storage { get; } = new();
    public List<StatusHistory> History { get; } = new();
    public int UpdateCount { get; private set; }

    public Task<Ticket?> GetByIdAsync(int id) => Task.FromResult(Storage.FirstOrDefault(t => t.Id == id));
    public Task<List<Ticket>> GetAllAsync() => Task.FromResult(Storage.ToList());
    public Task<int> CreateAsync(Ticket t) { t.Id = Storage.Count + 1; Storage.Add(t); return Task.FromResult(t.Id); }
    public Task UpdateAsync(Ticket t) { UpdateCount++; return Task.CompletedTask; }
    public Task ChangeStatusAsync(StatusHistory h)
    {
        History.Add(h);
        Storage.First(t => t.Id == h.TicketId).Status = h.ToStatus;
        return Task.CompletedTask;
    }
}

public class FakeEmployeeRepository : IEmployeeRepository
{
    public bool HasOpenTickets { get; set; }
    public int? DeletedId { get; private set; }

    public Task<List<Employee>> GetAllAsync() => Task.FromResult(new List<Employee>());
    public Task AddAsync(Employee e) => Task.CompletedTask;
    public Task<bool> HasOpenTicketsAsync(int id) => Task.FromResult(HasOpenTickets);
    public Task SoftDeleteAsync(int id) { DeletedId = id; return Task.CompletedTask; }
}

public class FixedClock(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}
