using System.Net;
using FieldEvents.Agent.Server;

namespace FieldEvents.Tests.AgentTests;

public class ServerClientTests
{
    [Theory]
    [InlineData(200, DeliveryOutcome.Delivered)]
    [InlineData(201, DeliveryOutcome.Delivered)]
    [InlineData(400, DeliveryOutcome.Rejected)]
    [InlineData(422, DeliveryOutcome.Rejected)]
    [InlineData(408, DeliveryOutcome.TransientFailure)]
    [InlineData(429, DeliveryOutcome.TransientFailure)]
    [InlineData(500, DeliveryOutcome.TransientFailure)]
    [InlineData(503, DeliveryOutcome.TransientFailure)]
    [InlineData(401, DeliveryOutcome.ConfigurationFault)]
    [InlineData(403, DeliveryOutcome.ConfigurationFault)]
    [InlineData(302, DeliveryOutcome.ConfigurationFault)]
    [InlineData(404, DeliveryOutcome.ConfigurationFault)]
    [InlineData(413, DeliveryOutcome.ConfigurationFault)]
    [InlineData(204, DeliveryOutcome.ConfigurationFault)]
    public void Response_codes_follow_the_contract(int status, DeliveryOutcome expected)
    {
        Assert.Equal(expected, ServerClient.Classify((HttpStatusCode)status));
    }
}
