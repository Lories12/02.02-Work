using System;
using System.Collections.Generic;
using System.Text;

namespace HelpDesk.Core
{
    public enum Priority { Low, Normal, High, Critical }
    public enum Status { New, InProgress, Resolved, Closed, Cancelled }

    public class DomainException(string message) : Exception(message);
    public class NotFoundException(string message) : Exception(message);

    public class Ticket
    {
        public int Id { get; set; }
        public int AuthorId { get; set; }
        public int EquipmentId { get; set; }
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";
        public Priority Priority { get; set; } = Priority.Normal;
        public Status Status { get; set; } = Status.New;
        public DateTimeOffset CreatedAt { get; set; }
        public int? AssigneeId { get; set; }
        public string? AssigneeName { get; set; }
        public DateTimeOffset Deadline => SlaCalculator.Deadline(CreatedAt, Priority);
        public List<StatusHistory> StatusHistory { get; set; } = new();
    }

    public record StatusHistory(int TicketId, Status FromStatus, Status ToStatus, DateTimeOffset ChangedAt, int ChangedBy);
    public record Named(int Id, string Name);
    public record Employee(int Id, string FullName, int RoleId, int SubdivisionId, string Role = "", string Subdivision = "");
    public record Equipment(int Id, string InventoryNumber, string Name, int SubdivisionId, string Subdivision = "");

    public interface ITicketRepository
    {
        Task<Ticket?> GetByIdAsync(int id);
        Task<List<Ticket>> GetAllAsync();
        Task<int> CreateAsync(Ticket ticket);
        Task UpdateAsync(Ticket ticket);
        Task ChangeStatusAsync(StatusHistory entry);
    }
    public interface IEmployeeRepository
    {
        Task<List<Employee>> GetAllAsync();
        Task AddAsync(Employee employee);
        Task<bool> HasOpenTicketsAsync(int id);
        Task SoftDeleteAsync(int id);
    }
    public interface IEquipmentRepository
    {
        Task<List<Equipment>> GetAllAsync();
        Task AddAsync(Equipment equipment);
        Task SoftDeleteAsync(int id);
    }
}
