// Copyright (c) ResulTus. All rights reserved.

using System.Net;
using System.Text;
using ResulTus.HttpClient;

using var response = new HttpResponseMessage(HttpStatusCode.Conflict)
{
    Content = new StringContent("{\"title\":\"Conflict\",\"status\":409}", Encoding.UTF8, "application/problem+json"),
};
var result = await response.ToResultAsync();
if (!result.Match(_ => false, error => error.Kind == HttpClientFailureKind.StatusError && error.Status == HttpStatusCode.Conflict))
    throw new InvalidOperationException("HTTP error mapping failed.");
