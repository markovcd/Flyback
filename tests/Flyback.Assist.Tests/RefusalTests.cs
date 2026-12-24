using Shouldly;
using Xunit;

namespace Flyback.Assist.Tests;

/// <summary>What an endpoint said went wrong, read one way whichever provider it is and wherever it is shown.</summary>
public class RefusalTests
{
    [Theory]
    [InlineData(401, """{"error":{"message":"Incorrect API key provided.","type":"invalid_request_error"}}""", "401: Incorrect API key provided.")]
    [InlineData(400, """{"error":{"message":"Unknown name \"foo\"."}}""", "400: Unknown name \"foo\".")]
    [InlineData(401, """{"error":"Invalid API key"}""", "401: Invalid API key")]
    [InlineData(429, """[{"error":{"code":429,"message":"Resource exhausted","status":"RESOURCE_EXHAUSTED"}}]""", "429: Resource exhausted")]
    public void A_complaint_repeats_what_the_endpoint_said(int status, string body, string said) =>
        Refusal.Complaint(status, body).ShouldBe(said);

    [Fact]
    public void An_error_with_no_message_is_shown_whole() =>
        Refusal.Complaint(400, """{"error":{"code":7}}""").Replace(" ", "").ReplaceLineEndings("").ShouldBe("""400:{"code":7}""");

    [Theory]
    [InlineData("""{"error":null}""")]
    [InlineData("""{"message":"elsewhere"}""")]
    [InlineData("[]")]
    [InlineData("<html>Bad Gateway</html>")]
    public void A_short_body_with_no_error_in_it_is_shown_as_it_came(string body) =>
        Refusal.Complaint(502, body).ShouldBe($"502: {body}");

    [Theory]
    [InlineData(0)]
    [InlineData(4000)]
    public void A_body_not_worth_showing_leaves_the_status(int length) =>
        Refusal.Complaint(500, new string('x', length)).ShouldBe("the endpoint answered 500.");

    /// <summary>A key given twice throws on its first read unless the parse refuses it, and a refusal is no place to fall over.</summary>
    [Fact]
    public void A_body_that_gives_a_key_twice_is_shown_as_it_came()
    {
        const string body = """{"error":"one","error":"two"}""";

        Refusal.Complaint(400, body).ShouldBe($"400: {body}");
        Probe.Detail(body).ShouldBe(body);
    }

    /// <summary>A survey repeats the endpoint's own sentence, and the whole of a body that has none.</summary>
    [Theory]
    [InlineData("""{"error":"model not found"}""", "model not found")]
    [InlineData("""{"error":{"message":"model not found"}}""", "model not found")]
    [InlineData("""{"error":{"code":7}}""", """{"error":{"code":7}}""")]
    [InlineData("<html>no</html>", "<html>no</html>")]
    public void A_survey_reads_the_same_sentence(string body, string said) => Probe.Detail(body).ShouldBe(said);
}
