using System;
using System.Collections.Generic;
using System.Text;

namespace HelpDesk.Core
{
    public class SlaCalculator
    {
        public static DateTimeOffset Deadline(DateTimeOffset createdAt, Priority priority) => createdAt.AddHours(priority switch
        {
            Priority.Critical => 4,
            Priority.High => 8,
            Priority.Normal => 24,
            Priority.Low => 72,
            _ => throw new ArgumentOutOfRangeException(nameof(priority))
        });

        public DateTimeOffset CalculateSlaDeadline(DateTimeOffset createdAt, Priority priority) => Deadline(createdAt, priority);
    }

    public class StatusTransitionValidator
    {
        public bool IsTransitionAllowed(Status from, Status to) => (from, to) is
            (Status.New, Status.InProgress) or (Status.New, Status.Cancelled) or
            (Status.InProgress, Status.Resolved) or (Status.InProgress, Status.Cancelled) or
            (Status.Resolved, Status.Closed);
    }

    public class TicketService(ITicketRepository tickets, IEmployeeRepository? employees = null, TimeProvider? clock = null)
    {
        private readonly TimeProvider _clock = clock ?? TimeProvider.System;
        private readonly StatusTransitionValidator _validator = new();

        private static void Validate(Ticket t)
        {
            if (string.IsNullOrWhiteSpace(t.Title)) throw new DomainException("Title: заголовок не может быть пустым");
            if (t.Title.Length > 200) throw new DomainException("Title: не более 200 символов");
            if (t.Description.Length > 2000) throw new DomainException("Description: не более 2000 символов");
            if (!Enum.IsDefined(t.Priority)) throw new DomainException("Priority: неизвестный приоритет");
        }

        private async Task<Ticket> GetAsync(int id) =>
            await tickets.GetByIdAsync(id) ?? throw new NotFoundException($"Заявка {id} не найдена");

        public async Task<int> CreateTicketAsync(Ticket ticket)
        {
            Validate(ticket);
            ticket.Status = Status.New;
            ticket.CreatedAt = _clock.GetUtcNow();
            return await tickets.CreateAsync(ticket);
        }

        public async Task UpdateTicketAsync(Ticket ticket)
        {
            Validate(ticket);
            var existing = await GetAsync(ticket.Id);
            if (existing.Status is Status.Closed or Status.Cancelled)
                throw new DomainException("Нельзя изменить завершённую заявку");
            await tickets.UpdateAsync(ticket);
        }

        public async Task AssignExecutorAsync(int ticketId, int employeeId)
        {
            var ticket = await GetAsync(ticketId);
            if (ticket.Status is Status.Closed or Status.Cancelled)
                throw new DomainException("Нельзя назначить исполнителя на завершённую заявку");
            ticket.AssigneeId = employeeId;
            await tickets.UpdateAsync(ticket);
        }

        public async Task ChangeStatusAsync(int ticketId, Status newStatus, int changedBy = 0)
        {
            var ticket = await GetAsync(ticketId);
            if (!_validator.IsTransitionAllowed(ticket.Status, newStatus))
                throw new DomainException($"Недопустимый переход: {ticket.Status} → {newStatus}");
            await tickets.ChangeStatusAsync(new StatusHistory(ticketId, ticket.Status, newStatus, _clock.GetUtcNow(), changedBy));
        }

        public async Task<List<Ticket>> GetOverdueTicketsAsync()
        {
            var now = _clock.GetUtcNow();
            return (await tickets.GetAllAsync())
                .Where(t => t.Status is Status.New or Status.InProgress && now > t.Deadline).ToList();
        }

        public async Task<Dictionary<Status, int>> GetStatisticsAsync()
        {
            var result = Enum.GetValues<Status>().ToDictionary(s => s, _ => 0);
            foreach (var ticket in await tickets.GetAllAsync())
                result[ticket.Status]++;
            return result;
        }

        public async Task<TimeSpan?> GetAverageResolutionTimeAsync()
        {
            var times = (await tickets.GetAllAsync())
                .SelectMany(t => t.StatusHistory.Where(h => h.ToStatus == Status.Resolved)
                    .Select(h => h.ChangedAt - t.CreatedAt)).ToList();
            return times.Count == 0 ? null : TimeSpan.FromTicks((long)times.Average(x => x.Ticks));
        }

        public async Task SoftDeleteEmployeeAsync(int employeeId)
        {
            var repo = employees ?? throw new InvalidOperationException("Не передан репозиторий сотрудников");
            if (await repo.HasOpenTicketsAsync(employeeId))
                throw new DomainException("У сотрудника есть незакрытые заявки");
            await repo.SoftDeleteAsync(employeeId);
        }
    }
}
