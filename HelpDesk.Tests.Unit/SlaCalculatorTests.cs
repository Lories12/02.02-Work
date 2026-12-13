using HelpDesk.Core;
using Xunit;

namespace HelpDesk.Tests.Unit;

public class SlaCalculatorTests
{
    private static readonly DateTimeOffset Start = new(2026, 10, 20, 10, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(Priority.Low, 72)]
    [InlineData(Priority.Normal, 24)]
    [InlineData(Priority.High, 8)]
    [InlineData(Priority.Critical, 4)]
    public void CalculateSlaDeadline_KnownPriority_ReturnsExpectedDeadline(Priority priority, int hours)
    {
        // Arrange
        var sut = new SlaCalculator();
        // Act
        var deadline = sut.CalculateSlaDeadline(Start, priority);
        // Assert
        Assert.Equal(Start.AddHours(hours), deadline);
    }

    [Fact]
    public void CalculateSlaDeadline_UnknownPriority_Throws()
    {
        // Arrange
        var sut = new SlaCalculator();
        // Act
        Action act = () => sut.CalculateSlaDeadline(Start, (Priority)999);
        // Assert
        var ex = Assert.Throws<ArgumentOutOfRangeException>(act);
        Assert.Contains("priority", ex.Message);
    }

    [Theory]
    [InlineData(239, 0)]
    [InlineData(240, 0)]
    [InlineData(241, 1)]
    public async Task GetOverdueTickets_CriticalAroundDeadline_ReturnsExpectedCount(int ageMinutes, int expected)
    {
        // Arrange
        var repo = new FakeTicketRepository();
        repo.Storage.Add(new Ticket { Id = 1, Priority = Priority.Critical, CreatedAt = Start });
        var sut = new TicketService(repo, clock: new FixedClock(Start.AddMinutes(ageMinutes)));
        // Act
        var overdue = await sut.GetOverdueTicketsAsync();
        // Assert
        Assert.Equal(expected, overdue.Count);
    }
}
