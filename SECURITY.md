# Security policy

## Supported versions

ResulTus follows Semantic Versioning. Security fixes land on the latest released minor line; older
lines receive a fix only when the owner decides a backport is warranted.

| Version | Supported |
| ------- | --------- |
| Latest released minor line of each package | yes |
| Older minor lines (including pre-1.0 lines) | no |

## Reporting a vulnerability

Do not open a public issue, and do not put exploit details in a pull request. Report privately
through GitHub's private vulnerability reporting: **Security → Advisories → Report a vulnerability**.
The report is visible only to the maintainers.

A useful report states:

- the package and version (`ResulTus`, `ResulTus.HttpClient`, …),
- the target framework and runtime,
- a minimal reproduction,
- the impact you believe it has,
- any mitigation you already found.

## What to expect

Reports are acknowledged as soon as the owner sees them. A confirmed issue gets a fix, a regression
test that fails before it, and a release note in `CHANGELOG.md` that describes the impact without
publishing the exploit. Credit is given in the advisory unless you ask otherwise.

## Dependency monitoring

The NuGet dependency audit workflow runs weekly and on manual dispatch. It restores the solution
with direct and transitive auditing against an explicit nuget.org advisory source, with no HTTP
cache. High/critical advisories and unavailable vulnerability data fail the run. The existing
pull-request dependency review remains a separate control.

Investigate the affected package, version, advisory and project in the restore diagnostics. Use
`dotnet nuget why` on the affected project and package to identify a transitive dependency path;
prefer updating the direct dependency or selecting a patched compatible version. Follow the
upstream project's reporting policy for third-party vulnerabilities. If a temporary suppression is
necessary, document the advisory identifier, rationale, owner, mitigation and a review/expiry date
in a separately reviewed change; never blanket-suppress audit warnings or treat source failures as
clean results.

## Scope

In scope: the published packages under `src/`, the analyzers and source generator, and the
serialization paths, including trimming and Native AOT behavior.

Out of scope: vulnerabilities in a framework or a third-party dependency (report them upstream),
and requests that would make the library impose an opinionated policy it deliberately does not have.
