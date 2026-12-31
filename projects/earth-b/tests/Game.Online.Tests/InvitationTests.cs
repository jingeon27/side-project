using EarthB.Online;

namespace EarthB.Tests;

public sealed class InvitationTests
{
    [Theory]
    [InlineData("ws://127.0.0.1:8787")]
    [InlineData("ws://192.168.0.14:8787/earth")]
    [InlineData("ws://172.31.255.254:8787/earth")]
    [InlineData("wss://example.org/earth")]
    public void SeparatesTheSecretFromTheRequestTarget(string host)
    {
        const string token = "test-credential-for-room";
        Assert.True(Invitation.TryParse(host + "#" + token, out var endpoint, out var key));
        Assert.Equal("/earth", endpoint.PathAndQuery);
        Assert.Equal(token, key);
        Assert.DoesNotContain(key, endpoint.AbsoluteUri);
    }

    [Theory]
    [InlineData("ws://example.org/earth#test-credential-for-room")]
    [InlineData("ws://172.32.0.1/earth#test-credential-for-room")]
    [InlineData("wss://example.org/earth?key=test-credential-for-room")]
    [InlineData("wss://user@example.org/earth#test-credential-for-room")]
    [InlineData("ws://127.0.0.1:8787/earth#short")]
    [InlineData("ws://127.0.0.1:8787/earth#test-credential\nsecond-line")]
    public void RejectsAmbiguousAddressesAndPlaintextInternetInvites(string input)
    {
        Assert.False(Invitation.TryParse(input, out _, out var key));
        Assert.Empty(key);
    }
}
