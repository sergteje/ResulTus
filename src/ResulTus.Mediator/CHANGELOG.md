# ResulTus.Mediator changelog

All notable changes to `ResulTus.Mediator` are documented in this file.

## [Unreleased]

### Added

- Wrapped-response templates for open generic behaviors and decorators: the first type parameter is
  the request and the interface response may be built from the remaining type parameters, such as
  `IPipelineBehavior<TRequest, Result<TSuccess, TError>>` or
  `IPipelineBehavior<TRequest, Result<TSuccess>>`. The generator closes the component per matching
  handler and skips non-matching responses.
