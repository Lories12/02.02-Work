using HelpDesk.Core;
using Xunit;

namespace HelpDesk.Tests.Unit;

public class StatusTransitionValidatorTests
{
    [Theory]
    [InlineData(Status.New, Status.InProgress)]
    [InlineData(Status.New, Status.Cancelled)]
    [InlineData(Status.InProgress, Status.Resolved)]
    [InlineData(Status.InProgress, Status.Cancelled)]
    [InlineData(Status.Resolved, Status.Closed)]
    public void IsTransitionAllowed_ValidTransition_ReturnsTrue(Status from, Status to)
    {
        // Arrange
        var sut = new StatusTransitionValidator();
        // Act
        var result = sut.IsTransitionAllowed(from, to);
        // Assert
        Assert.True(result);
    }

    public static IEnumerable<object[]> InvalidTransitions()
    {
        var allowed = new[]
        {
            (Status.New, Status.InProgress), (Status.New, Status.Cancelled),
            (Status.InProgress, Status.Resolved), (Status.InProgress, Status.Cancelled),
            (Status.Resolved, Status.Closed)
        };
        foreach (var from in Enum.GetValues<Status>())
            foreach (var to in Enum.GetValues<Status>())
                if (!allowed.Contains((from, to)))
                    yield return new object[] { from, to };
    }

    [Theory]
    [MemberData(nameof(InvalidTransitions))]
    public void IsTransitionAllowed_InvalidTransition_ReturnsFalse(Status from, Status to)
    {
        // Arrange
        var sut = new StatusTransitionValidator();
        // Act
        var result = sut.IsTransitionAllowed(from, to);
        // Assert
        Assert.False(result);
    }
}
