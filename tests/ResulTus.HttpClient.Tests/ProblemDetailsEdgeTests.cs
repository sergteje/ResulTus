// Copyright (c) ResulTus. All rights reserved.

using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using ResulTus.HttpClient;
using Xunit;

namespace ResulTus.HttpClient.Tests;

/// <summary>
/// Tests for the RFC 9457 model edges: equality across extension dictionaries, the null
/// comparisons, and the problem parser's strictness rules. Every non-covered case in the model
/// file reads as an input a real server could legally emit.
/// </summary>
public class ProblemDetailsEdgeTests
{
    private static readonly Func<string, JsonElement> JsonOf = text =>
        JsonDocument.Parse(text).RootElement.Clone();

    /// <summary>
    /// GIVEN two documents carrying the same extension members
    /// WHEN they are compared and hashed
    /// THEN they must be equal and hash alike; a different extension value must break both.
    /// </summary>
    [Fact]
    public void Documents_WithEqualExtensions_ShouldBeEqualAndHashAlike()
    {
        var left = new HttpProblemDetails(extensions: new Dictionary<string, JsonElement>
        {
            ["balance"] = JsonOf("42"),
            ["retries"] = JsonOf("3"),
        });
        var right = new HttpProblemDetails(extensions: new Dictionary<string, JsonElement>
        {
            ["balance"] = JsonOf("42"),
            ["retries"] = JsonOf("3"),
        });

        left.Should().Be(right);
        (left == right).Should().BeTrue();
        left.GetHashCode().Should().Be(right.GetHashCode());
        (left != right).Should().BeFalse();
    }

    /// <summary>
    /// GIVEN independently parsed extensions whose structure is equal despite reordered properties,
    /// escaped strings or interleaved duplicate names
    /// WHEN used in a set or dictionary
    /// THEN both the problem and its containing error are interchangeable keys.
    /// </summary>
    [Theory]
    [InlineData("""{"a":1,"b":[true,null,{"word":"\u0061"}]}""", """{"b":[true,null,{"word":"a"}],"a":1}""")]
    [InlineData("""{"x":1,"y":true,"x":2}""", """{"y":true,"x":1,"x":2}""")]
#if NET9_0_OR_GREATER
    [InlineData("""{"a":1,"b":[-0,1e1000,0.00120]}""", """{"b":[0.0,10e999,12e-4],"a":1.0}""")]
    [InlineData("100", "1e2")]
    [InlineData("-0e-100", "0")]
#endif
    public void Documents_WithStructurallyEquivalentExtensions_ShouldWorkAsHashKeys(string first, string second)
    {
        var left = new HttpProblemDetails(extensions: new Dictionary<string, JsonElement>
        {
            ["nested"] = JsonOf(first),
            ["other"] = JsonOf("false"),
        });
        var right = new HttpProblemDetails(extensions: new Dictionary<string, JsonElement>
        {
            ["other"] = JsonOf("false"),
            ["nested"] = JsonOf(second),
        });

        left.Should().Be(right);
        left.GetHashCode().Should().Be(right.GetHashCode());
        new HashSet<HttpProblemDetails> { left }.Contains(right).Should().BeTrue();
        new Dictionary<HttpProblemDetails, int> { [left] = 42 }.TryGetValue(right, out var value).Should().BeTrue();
        value.Should().Be(42);

        var leftError = HttpClientError.StatusError(HttpStatusCode.Conflict, left);
        var rightError = HttpClientError.StatusError(HttpStatusCode.Conflict, right);
        leftError.Should().Be(rightError);
        leftError.GetHashCode().Should().Be(rightError.GetHashCode());
        new HashSet<HttpClientError> { leftError }.Contains(rightError).Should().BeTrue();
    }

    /// <summary>Arrays and the order of repeated property names remain significant.</summary>
    [Theory]
    [InlineData("[1,2]", "[2,1]")]
    [InlineData("""{"x":1,"x":2}""", """{"x":2,"x":1}""")]
    [InlineData("9007199254740992", "9007199254740993")]
    [InlineData("1e1000", "2e1000")]
    public void Documents_WithDifferentJsonContent_ShouldBeUnequal(string first, string second)
    {
        var left = new HttpProblemDetails(extensions: new Dictionary<string, JsonElement> { ["value"] = JsonOf(first) });
        var right = new HttpProblemDetails(extensions: new Dictionary<string, JsonElement> { ["value"] = JsonOf(second) });

        left.Should().NotBe(right);
    }

    /// <summary>
    /// GIVEN two documents whose extension members carry different values
    /// WHEN they are compared
    /// THEN they must be unequal, and the != operator must reflect it.
    /// </summary>
    [Fact]
    public void Documents_WithDifferentExtensionValues_ShouldBeUnequal()
    {
        var left = new HttpProblemDetails(extensions: new Dictionary<string, JsonElement>
        {
            ["attempts"] = JsonOf("1"),
        });
        var right = new HttpProblemDetails(extensions: new Dictionary<string, JsonElement>
        {
            ["attempts"] = JsonOf("2"),
        });

        left.Should().NotBe(right);
        (left != right).Should().BeTrue();
        left!.GetHashCode().Should().NotBe(right!.GetHashCode());
    }

    /// <summary>
    /// GIVEN an instance document compared against null, itself, and a same-content document
    /// WHEN Equals or the == operator runs
    /// THEN they must behave per the contract: null unequal, reference equal, content equal.
    /// </summary>
    [Fact]
    public void NullAndReferenceComparisons_ShouldFollowTheContract()
    {
        var document = new HttpProblemDetails(title: "unavailable");

        document.Equals(null as HttpProblemDetails).Should().BeFalse();
        HttpProblemDetails? nullDocument = null;
        (document == nullDocument).Should().BeFalse();
        (nullDocument == document).Should().BeFalse();
        document.Equals(document).Should().BeTrue();
        document.Should().Be(new HttpProblemDetails(title: "unavailable"));
    }

    /// <summary>
    /// GIVEN a non-2xx response whose problem body is NOT a JSON object
    /// WHEN <c>ToResultAsync&lt;T&gt;</c> runs
    /// THEN the failure MUST carry the raw status error with the parser's JsonException nested
    /// and no ProblemDetails.
    /// </summary>
    [Fact]
    public async Task NonObjectProblemBody_ShouldProduceAStatusErrorWithTheParseException()
    {
        var response = new HttpResponseMessage(HttpStatusCode.NotFound)
        {
            Content = new StringContent("[]", Encoding.UTF8, "application/problem+json"),
        };

        var result = await response.ToResultAsync<string>(new JsonSerializerOptions(), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeFalse();
        result.Deconstruct(out _, out var value, out var failure);
        failure!.Kind.Should().Be(HttpClientFailureKind.StatusError);
        failure.ProblemDetails.Should().BeNull();
        failure.Exception.Should().BeOfType<JsonException>();
    }

    /// <summary>
    /// GIVEN problem bodies that violate the member-shape rules, plus the legal null members
    /// WHEN they are parsed
    /// THEN the numeric <c>type</c> and the string <c>status</c> must be rejected with a
    /// JsonException, and the null members must parse to unset.
    /// </summary>
    [Fact]
    public async Task MemberShapeViolations_ShouldBeRejectedAndLegalNullsAccepted()
    {
        async Task<(Exception? Thrown, HttpProblemDetails? Problem)> TryParse(string body)
        {
            var response = new HttpResponseMessage(HttpStatusCode.Conflict)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/problem+json"),
            };

            var result = await response.ToResultAsync<string>(new JsonSerializerOptions(), TestContext.Current.CancellationToken);
            result.IsSuccess.Should().BeFalse();
            result.Deconstruct(out _, out var value, out var failure);
            return (failure!.Exception, failure!.ProblemDetails);
        }

        var numericType = await TryParse("""{"title":"t","type":123}""");
        numericType.Problem.Should().BeNull();
        numericType.Thrown.Should().BeOfType<JsonException>();

        var stringStatus = await TryParse("""{"status":"four hundred nine"}""");
        stringStatus.Problem.Should().BeNull();
        stringStatus.Thrown.Should().BeOfType<JsonException>();

        var nullStatus = await TryParse("""{"status":null,"title":"ok"}""");
        nullStatus.Problem!.Title.Should().Be("ok");
        nullStatus.Problem.Status.Should().BeNull();

        var nullType = await TryParse("""{"type":null,"title":"ok"}""");
        nullType.Problem!.Type.Should().BeNull();
    }

    /// <summary>
    /// GIVEN a remote problem document with a duplicate extension member
    /// WHEN any response-conversion overload reads it
    /// THEN the failure preserves the HTTP status, with a JsonException and no parsed document.
    /// </summary>
    [Theory]
    [InlineData("raw")]
    [InlineData("options")]
    [InlineData("metadata")]
    public async Task DuplicateExtensionMembers_ShouldProduceAStatusErrorWithTheParseException(string route)
    {
        using var response = new HttpResponseMessage(HttpStatusCode.Conflict)
        {
            Content = new StringContent(
                """{"title":"conflict","traceId":"first","traceId":"second"}""",
                Encoding.UTF8,
                "application/problem+json"),
        };
        var token = TestContext.Current.CancellationToken;

        static HttpClientError GetFailure<T>(Result<T, HttpClientError> result)
        {
            result.IsFailure.Should().BeTrue();
            result.TryGetError(out var failure).Should().BeTrue();
            return failure!;
        }

        var error = route switch
        {
            "raw" => GetFailure(await response.ToResultAsync(token)),
            "options" => GetFailure(await response.ToResultAsync<TestPayload>(new JsonSerializerOptions(), token)),
            "metadata" => GetFailure(await response.ToResultAsync(TestJsonContext.Default.TestPayload, token)),
            _ => throw new ArgumentOutOfRangeException(nameof(route)),
        };

        error.Kind.Should().Be(HttpClientFailureKind.StatusError);
        error.Status.Should().Be(HttpStatusCode.Conflict);
        error.ProblemDetails.Should().BeNull();
        error.Exception.Should().BeOfType<JsonException>();
    }
    /// <summary>
    /// GIVEN a remote problem with a duplicate decoded standard member
    /// WHEN all conversion overloads read it
    /// THEN the actual status and parse exception survive and no ambiguous document is exposed.
    /// </summary>
    [Theory]
    [InlineData("""{"type":"first","type":"second"}""")]
    [InlineData("""{"title":"first","title":"second"}""")]
    [InlineData("""{"status":400,"status":500}""")]
    [InlineData("""{"detail":"first","detail":"second"}""")]
    [InlineData("""{"instance":"first","instance":"second"}""")]
    [InlineData("""{"title":"same","title":"same"}""")]
    [InlineData("""{"type":null,"type":"second"}""")]
    [InlineData("""{"type":"first","type":null}""")]
    [InlineData("""{"title":null,"title":"second"}""")]
    [InlineData("""{"title":"first","title":null}""")]
    [InlineData("""{"status":null,"status":500}""")]
    [InlineData("""{"status":400,"status":null}""")]
    [InlineData("""{"detail":null,"detail":"second"}""")]
    [InlineData("""{"detail":"first","detail":null}""")]
    [InlineData("""{"instance":null,"instance":"second"}""")]
    [InlineData("""{"instance":"first","instance":null}""")]
    [InlineData("""{"title":"first","\u0074itle":"second"}""")]
    public async Task DuplicateStandardMembers_ShouldProduceAStatusErrorWithTheParseException(string body)
    {
        var token = TestContext.Current.CancellationToken;

        static void AssertMalformed<T>(Result<T, HttpClientError> result)
        {
            result.IsFailure.Should().BeTrue();
            result.TryGetError(out var error).Should().BeTrue();
            error!.Kind.Should().Be(HttpClientFailureKind.StatusError);
            error.Status.Should().Be(HttpStatusCode.Conflict);
            error.ProblemDetails.Should().BeNull();
            error.Exception.Should().BeOfType<JsonException>();
        }

        HttpResponseMessage NewResponse() => new(HttpStatusCode.Conflict)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/problem+json"),
        };

        using var raw = NewResponse();
        using var options = NewResponse();
        using var metadata = NewResponse();
        AssertMalformed(await raw.ToResultAsync(token));
        AssertMalformed(await options.ToResultAsync<TestPayload>(new JsonSerializerOptions(), token));
        AssertMalformed(await metadata.ToResultAsync(TestJsonContext.Default.TestPayload, token));
    }

    /// <summary>
    /// GIVEN case-distinct top-level names and duplicate names within an opaque extension object
    /// WHEN the problem is parsed
    /// THEN standard names remain case-sensitive and nested extension JSON is retained.
    /// </summary>
    [Fact]
    public async Task CaseDistinctAndNestedMembers_ShouldRetainTheirExtensionSemantics()
    {
        using var response = new HttpResponseMessage(HttpStatusCode.Conflict)
        {
            Content = new StringContent(
                """{"title":"standard","Title":"extension","extra":{"x":1,"x":2}}""",
                Encoding.UTF8,
                "application/problem+json"),
        };

        var result = await response.ToResultAsync(TestContext.Current.CancellationToken);
        result.TryGetError(out var error).Should().BeTrue();
        error!.ProblemDetails!.Title.Should().Be("standard");
        error.ProblemDetails.Extensions!["Title"].GetString().Should().Be("extension");
        error.ProblemDetails.Extensions["extra"].EnumerateObject().Count().Should().Be(2);
    }
}
