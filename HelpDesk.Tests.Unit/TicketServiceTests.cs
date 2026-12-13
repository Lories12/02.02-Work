using HelpDesk.Core;
using Xunit;

namespace HelpDesk.Tests.Unit;

public class TicketServiceTests
{
    private readonly FakeTicketRepository _repo = new();

    [Theory]
    [InlineData("   ", 0, Priority.Normal, "Title")]
    [InlineData("Тест", 2001, Priority.Normal, "Description")]
    [InlineData("Тест", 0, (Priority)999, "Priority")]
    public async Task CreateTicket_InvalidInput_ThrowsDomainException(string title, int length, Priority priority, string field)
    {
        // Arrange
        var sut = new TicketService(_repo);
        var ticket = new Ticket { Title = title, Description = new string('a', length), Priority = priority };
        // Act
        var ex = await Assert.ThrowsAsync<DomainException>(() => sut.CreateTicketAsync(ticket));
        // Assert
        Assert.Contains(field, ex.Message);
    }

    [Fact]
    public async Task CreateTicket_DescriptionAtLimit_SavesTicket()
    {
        // Arrange
        var sut = new TicketService(_repo);
        // Act
        await sut.CreateTicketAsync(new Ticket { Title = "Тест", Description = new string('a', 2000) });
        // Assert
        Assert.Single(_repo.Storage);
    }

    [Theory]
    [InlineData(Status.Closed)]
    [InlineData(Status.Cancelled)]
    public async Task UpdateTicket_TerminalTicket_ThrowsDomainException(Status status)
    {
        _repo.Storage.Add(new Ticket { Id = 1, Status = status });
        var sut = new TicketService(_repo);

        var ex = await Assert.ThrowsAsync<DomainException>(() => sut.UpdateTicketAsync(new Ticket { Id = 1, Title = "Изменение" }));

        Assert.Contains("завершённую заявку", ex.Message);
        Assert.Equal(0, _repo.UpdateCount);
    }

    [Fact]
    public async Task ChangeStatus_ClosedToNew_ThrowsDomainException()
    {
        // Arrange
        _repo.Storage.Add(new Ticket { Id = 1, Status = Status.Closed });
        var sut = new TicketService(_repo);
        // Act
        var ex = await Assert.ThrowsAsync<DomainException>(() => sut.ChangeStatusAsync(1, Status.New));
        // Assert
        Assert.Contains("Недопустимый переход", ex.Message);
    }

    [Fact]
    public async Task ChangeStatus_NewToInProgress_WritesHistory()
    {
        // Arrange
        _repo.Storage.Add(new Ticket { Id = 1, Status = Status.New });
        var sut = new TicketService(_repo);
        // Act
        await sut.ChangeStatusAsync(1, Status.InProgress, 2);
        // Assert
        var entry = Assert.Single(_repo.History);
        Assert.Equal(Status.InProgress, entry.ToStatus);
    }

    [Fact]
    public async Task ChangeStatus_UnknownId_ThrowsNotFoundException()
    {
        // Arrange
        var sut = new TicketService(_repo);
        // Act
        var ex = await Assert.ThrowsAsync<NotFoundException>(() => sut.ChangeStatusAsync(99, Status.InProgress));
        // Assert
        Assert.Contains("99", ex.Message);
    }

    [Fact]
    public async Task SoftDeleteEmployee_HasOpenTickets_ThrowsDomainException()
    {
        // Arrange
        var sut = new TicketService(_repo, new FakeEmployeeRepository { HasOpenTickets = true });
        // Act
        var ex = await Assert.ThrowsAsync<DomainException>(() => sut.SoftDeleteEmployeeAsync(2));
        // Assert
        Assert.Contains("незакрытые", ex.Message);
    }

    [Fact]
    public async Task SoftDeleteEmployee_NoOpenTickets_DeletesEmployee()
    {
        // Arrange
        var employees = new FakeEmployeeRepository();
        var sut = new TicketService(_repo, employees);
        // Act
        await sut.SoftDeleteEmployeeAsync(2);
        // Assert
        Assert.Equal(2, employees.DeletedId);
    }
}
