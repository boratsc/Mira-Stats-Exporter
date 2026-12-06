using System;
using TownOfUsStatsExporter.Export;
using Xunit;

public class TransportPolicyTests
{
    [Theory]
    [InlineData("https://clair.example.com/among-data", true)]
    [InlineData("http://localhost:4110/among-data", true)]
    [InlineData("http://127.0.0.1/among-data", true)]
    [InlineData("http://192.168.1.181:4110/among-data", true)]
    [InlineData("http://10.0.0.5/among-data", true)]
    [InlineData("http://172.20.1.1/among-data", true)]
    [InlineData("http://[fd00::1]/among-data", true)]
    [InlineData("http://clair.example.com/among-data", false)]
    [InlineData("http://8.8.8.8/among-data", false)]
    [InlineData("http://172.32.0.1/among-data", false)]
    [InlineData("http://[2001:db8::1]/among-data", false)]
    [InlineData("ftp://192.168.1.1/among-data", false)]
    public void IsAllowed(string url, bool expected) =>
        Assert.Equal(expected, TransportPolicy.IsAllowed(new Uri(url)));
}
