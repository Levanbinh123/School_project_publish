using SchoolProject.Utilities;
using Xunit;

namespace SchoolProject.Tests;

public class RolePolicyTests
{
    [Theory]
    [InlineData("Admin", true)]
    [InlineData("Teacher", true)]
    [InlineData("Student", true)]
    [InlineData("Accountant", false)]
    [InlineData("Unknown", false)]
    public void OnlyThreeRolesAreSupported(string role, bool allowed)
    {
        Assert.Equal(allowed, WebSiteRole.IsSupported(role));
        Assert.Equal(allowed, WebSiteRole.HasSupportedRoles(new[] { role }));
    }

    [Fact]
    public void LegacyOrEmptyRolesCannotAuthenticate()
    {
        Assert.False(WebSiteRole.HasSupportedRoles(Array.Empty<string>()));
        Assert.False(WebSiteRole.HasSupportedRoles(new[] { "Admin", "Accountant" }));
        Assert.True(WebSiteRole.HasSupportedRoles(new[] { "Admin" }));
    }
}
