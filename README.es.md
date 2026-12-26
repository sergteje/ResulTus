# ResulTus

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="assets/branding/logo-dark.png">
  <img src="assets/branding/logo-light.png" alt="ResulTus - Make every result count." width="540">
</picture>

[![CI](https://github.com/sergteje/ResulTus/actions/workflows/ci.yml/badge.svg?branch=main&label=CI)](https://github.com/sergteje/ResulTus/actions/workflows/ci.yml)
[![Docs](https://github.com/sergteje/ResulTus/actions/workflows/docs-pages.yml/badge.svg?branch=main&label=docs)](https://sergteje.github.io/ResulTus/)
[![License](https://img.shields.io/github/license/sergteje/ResulTus?label=license)](https://github.com/sergteje/ResulTus/blob/main/LICENSE)
[![.NET 8–11](https://img.shields.io/badge/.NET-8%20%7C%209%20%7C%2010%20%7C%2011-512BD4)](docs/compiler-compatibility.md)
[![25 packages](https://img.shields.io/badge/NuGet%20packages-25-004880)](https://www.nuget.org/profiles/sergteje)
[![Native AOT samples — CI verified](https://img.shields.io/badge/Native%20AOT%20samples-CI%20verified-2E7D32)](https://github.com/sergteje/ResulTus/actions/runs/52021568523)
[![Compiler .NET SDK 11](https://img.shields.io/badge/Compiler%20SDK-.NET%2011-512BD4)](docs/compiler-compatibility.md)

[![GitHub stars](https://img.shields.io/github/stars/sergteje/ResulTus?style=flat)](https://github.com/sergteje/ResulTus/stargazers)
[![Core NuGet](https://img.shields.io/nuget/v/ResulTus?label=core%20NuGet)](https://www.nuget.org/packages/ResulTus)
[![Core downloads](https://img.shields.io/nuget/dt/ResulTus?label=core%20downloads)](https://www.nuget.org/packages/ResulTus)

[English](README.md) · **Español**

## Un ecosistema modular de programación funcional y Railway Oriented Programming para .NET

**Representa los fallos esperados como valores. Compón la ruta de éxito. Gestiona el fallo explícitamente.**

ResulTus es más que un tipo `Result`: reúne 25 paquetes NuGet instalables de forma independiente para construir flujos de aplicación funcionales, con integraciones opcionales, generación de código en compilación y herramientas de desarrollo. Comienza con el núcleo pequeño y los operadores de composición; añade únicamente las capacidades que tu aplicación necesite.

- **Fundamentos funcionales:** resultados y errores fuertemente tipados, composición síncrona/asíncrona, uniones y colecciones.
- **Composición de aplicaciones:** validación, mapping generado, pipelines de Mediator y workflows con compensación.
- **Fronteras:** respuestas HTTP, ProblemDetails, resiliencia, serialización, observabilidad y aserciones de pruebas.
- **Soporte del compilador:** analizadores y generadores opcionales para diagnósticos e implementaciones en compilación.

[Explorar la documentación](https://sergteje.github.io/ResulTus/) · [Todos los paquetes en NuGet](https://www.nuget.org/profiles/sergteje) · [Versiones publicadas](https://github.com/sergteje/ResulTus/releases) · [Catálogo de paquetes](#paquetes)

## Inicio rápido

Desde un proyecto .NET existente (targets de runtime .NET 8–11):

```bash
dotnet add package ResulTus
dotnet add package ResulTus.Extensions
```

### Compón un resultado esperado en 30 segundos

```csharp
using ResulTus;
using ResulTus.Extensions;

Result<int> quantity = int.TryParse("42", out var count)
    ? Result<int>.Success(count)
    : Result<int>.Failure(Error.Validation("NOT_A_NUMBER"));

string message = quantity
    .Ensure(n => n > 0, Error.Validation("NOT_POSITIVE"))
    .Map(n => $"Quantity: {n}")
    .Match(onSuccess: value => value, onFailure: error => error.Code);
// "Quantity: 42"
```

`Ensure` y `Map` se ejecutan en la ruta de éxito; se conserva un fallo existente. `Match` hace explícitos ambos resultados. Los tres niveles son `Result` (sin valor), `Result<T>` (valor con `Error` compartido) y `Result<TSuccess, TError>` (valor con un error tipado). Un fallo esperado no es una excepción.

### Compón un éxito anulable con trabajo asíncrono

```csharp
using System.Threading.Tasks;
using ResulTus;
using ResulTus.Extensions;

Result<string?> lookup = Result<string?>.Success(" Ada ");

Result<string> name = await lookup
    .RequireValue(() => Error.NotFound("USER_NOT_FOUND"))
    .Ensure(value => !string.IsNullOrWhiteSpace(value), Error.Validation("EMPTY_NAME"))
    .BindAsync((value, _) => ValueTask.FromResult(Result<string>.Success(value.Trim())));
```

Un éxito con null es válido hasta que el llamador exige explícitamente un valor. `RequireValue` utiliza un error diferido y definido por el llamador para null; `BindAsync` directo encadena un resultado asíncrono desde uno síncrono sin propagar manualmente el fallo existente. El `ValueTask` completado mantiene el ejemplo autocontenido; un servicio real puede proporcionar una operación asíncrona.

### Captura y recupera un resultado asíncrono

```csharp
using System.IO;
using System.Threading.Tasks;
using ResulTus;
using ResulTus.Extensions;

Result<string> settings = await Result.TryResultAsync<string>(
        async ct => Result<string>.Success(await File.ReadAllTextAsync("settings.txt", ct)),
        ex => ex is FileNotFoundException
            ? Error.NotFound("SETTINGS_NOT_FOUND")
            : Error.Unexpected("SETTINGS_READ_FAILED"))
    .RecoverResultAsync((error, _) => ValueTask.FromResult(
        error.Code == "SETTINGS_NOT_FOUND"
            ? Result<string>.Success("{}")
            : Result<string>.Failure(error)));
```

`TryResultAsync` captura la excepción clasificada en una frontera explícita sin crear `Result<Result<T>>`. `RecoverResultAsync` se ejecuta únicamente ante un fallo y puede producir un éxito alternativo o conservar el fallo. Solo se utiliza el valor predeterminado si falta el archivo de configuración. La cancelación sigue siendo flujo de control: `OperationCanceledException` se propaga, no se transforma en un fallo de negocio.

Consulta [operaciones funcionales](docs/functional-operations.md), incluidas las sobrecargas exactas Task/ValueTask y tipadas, y [conceptos del núcleo](docs/core-concepts.md) para la semántica de default/null. No utilices el patrón Result para ocultar errores de programación.

## Paquetes

Los 25 paquetes siguientes tienen versiones publicadas en [NuGet.org](https://www.nuget.org/profiles/sergteje). Los contadores dinámicos de la cabecera corresponden solo al paquete núcleo `ResulTus`, no a todos los paquetes. Instala cualquier paquete por separado con `dotnet add package <package-id>`; cada uno enlaza a su README especializado. Siguen [ciclos SemVer independientes](odd/specs/versioning.md). Las versiones sin sufijo de prepublicación inferiores a 1.0 siguen siendo APIs pre-1.0: sus versiones menores pueden incluir cambios incompatibles, según el changelog del paquete.

### Fundamentos funcionales

| Paquete | NuGet | Función |
| --- | --- | --- |
| [`ResulTus`](src/ResulTus/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus) | Tipos de resultado inline, errores compartidos o tipados y captura asíncrona de excepciones sin anidamiento. |
| [`ResulTus.Extensions`](src/ResulTus.Extensions/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Extensions) | Composición ROP, operadores síncronos/asíncronos, LINQ, estrechamiento de nulabilidad y recuperación. |
| [`ResulTus.Collections`](src/ResulTus.Collections/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Collections) | Recorrido y agregación de resultados, procesamiento paralelo acotado e informes por lotes incrementales. |
| [`ResulTus.Union`](src/ResulTus.Union/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Union) | Option, Either, Union, operadores funcionales, interoperabilidad con Result y JSON estricto opcional. |
| [`ResulTus.Union.SourceGenerators`](src/ResulTus.Union.SourceGenerators/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Union.SourceGenerators) | Uniones discriminadas en compilación, incluidas las formas genéricas de nivel superior compatibles. |
| [`ResulTus.Serialization`](src/ResulTus.Serialization/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Serialization) | Convertidores System.Text.Json, formato estable de resultado y lectura estricta explícita de Error. |

### Composición de aplicaciones

| Paquete | NuGet | Función |
| --- | --- | --- |
| [`ResulTus.Mediator`](src/ResulTus.Mediator/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Mediator) | Despacho ValueTask compatible con Result, selección de módulos, pipelines de solicitudes/streaming y contratos de notificaciones. |
| [`ResulTus.Mediator.SourceGenerators`](src/ResulTus.Mediator.SourceGenerators/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Mediator.SourceGenerators) | Genera en compilación el despacho, la composición de pipelines y el registro en DI. |
| [`ResulTus.Mapper`](src/ResulTus.Mapper/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Mapper) | Declaraciones de mapping, creación/actualización/proyección y políticas estrictas opcionales de miembros de origen/destino. |
| [`ResulTus.Mapper.SourceGenerators`](src/ResulTus.Mapper.SourceGenerators/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Mapper.SourceGenerators) | Mapping generado incremental, colecciones, miembros anidados, convertidores y diagnósticos. |
| [`ResulTus.Workflow`](src/ResulTus.Workflow/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Workflow) | Workflows secuenciales en proceso, ramificación, subworkflows reutilizables y compensaciones en orden inverso. |

### Validación y contratos

| Paquete | NuGet | Función |
| --- | --- | --- |
| [`ResulTus.Validation`](src/ResulTus.Validation/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Validation) | Incidencias e informes de validación estructurados y selección de DataAnnotations. |
| [`ResulTus.Validation.FluentValidation`](src/ResulTus.Validation.FluentValidation/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Validation.FluentValidation) | Adaptador opcional de FluentValidation con selección de reglas y contextos por llamada. |
| [`ResulTus.Contracts`](src/ResulTus.Contracts/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Contracts) | Contratos fluidos y declarativos, reglas personalizadas/asíncronas y validación anidada y de colecciones. |
| [`ResulTus.Contracts.SourceGenerators`](src/ResulTus.Contracts.SourceGenerators/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Contracts.SourceGenerators) | Genera validadores y diagnósticos, incluidos los contratos genéricos de nivel superior compatibles. |
| [`ResulTus.Contracts.Mediator`](src/ResulTus.Contracts.Mediator/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Contracts.Mediator) | Comportamiento opcional de validación de contratos en el pipeline e integración con DI. |

### HTTP y resiliencia

| Paquete | NuGet | Función |
| --- | --- | --- |
| [`ResulTus.AspNetCore`](src/ResulTus.AspNetCore/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.AspNetCore) | Conversión de Result a HTTP, ProblemDetails RFC 9457, DTO de paginación explícita y metadatos de endpoints. |
| [`ResulTus.HttpClient`](src/ResulTus.HttpClient/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.HttpClient) | Fallos tipados de transporte/HTTP, tratamiento de JSON y descargas en streaming acotadas; sin reintentos implícitos. |
| [`ResulTus.Resilience`](src/ResulTus.Resilience/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Resilience) | Reintentos/backoff, timeout, circuit breaker, hedging, limitación de frecuencia y telemetría sobre resultados. |
| [`ResulTus.Resilience.DependencyInjection`](src/ResulTus.Resilience.DependencyInjection/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Resilience.DependencyInjection) | Registro opcional de políticas de resiliencia predeterminadas y con nombre/clave. |

### Observabilidad y herramientas de desarrollo

| Paquete | NuGet | Función |
| --- | --- | --- |
| [`ResulTus.Logging`](src/ResulTus.Logging/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Logging) | Campos estructurados de resultado en ILogger y supresión opcional de mensajes. |
| [`ResulTus.Diagnostics`](src/ResulTus.Diagnostics/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Diagnostics) | Instrumentación y mediciones opcionales mediante Activity/DiagnosticListener. |
| [`ResulTus.Analyzers`](src/ResulTus.Analyzers/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Analyzers) | Nueve diagnósticos Roslyn para usos incorrectos de Result y errores de composición. |
| [`ResulTus.SourceGenerators`](src/ResulTus.SourceGenerators/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.SourceGenerators) | Fábricas de errores y constantes de código generadas en compilación, con diagnósticos. |
| [`ResulTus.Testing`](src/ResulTus.Testing/README.md) | [NuGet](https://www.nuget.org/packages/ResulTus.Testing) | Aserciones de resultados y validación de contratos independientes del framework de tests. |

## El contrato

- Las operaciones del núcleo que no materializan resultados están sujetas a una regla estricta de **0 B de asignación** en las dos rutas. El benchmark de construcción registrado mide [0 B tanto en éxito como en fallo](docs/performance.md#allocation--measured-2026-10-29), incluido el fallo con un mensaje distinto suministrado. Esto no implica asignación cero en toda una aplicación, creación de mensajes, delegados, E/S u operadores que materializan resultados.
- El diseño inline es una decisión medida con contrapartidas: `Error` ocupa 24 B, `Result<int>` ocupa 32 B y el nivel genérico medido ocupa 13 B con un error sin referencias ([decisión de layout](docs/performance.md#42-struct-size-is-a-design-problem-not-a-match-problem--resolved-2026-10-28), [medición del nivel genérico](docs/performance.md#45-generic-tier--packed-13-b-versus-aligned-16-b-measured-2026-10-29)).
- Se accede al valor del resultado mediante `Match`, `TryGetValue` y los métodos explícitos de valor alternativo, no mediante una propiedad `Value` directa. Los [analizadores](src/ResulTus.Analyzers/README.md) opcionales informan en compilación de resultados incorrectos o ignorados; los [generadores](src/ResulTus.SourceGenerators/README.md) opcionales crean fábricas de errores y constantes.
- Las integraciones son opcionales. El núcleo permanece independiente de HTTP, DI, logging, ORM y políticas de resiliencia.

## Benchmarks

El [charter de rendimiento](docs/performance.md) es la fuente de referencia de las filas medidas, la configuración, las fechas y la metodología de comparación. Recoge las contrapartidas junto con las mejoras, incluido el tamaño inline del nivel predeterminado y los costes de recorrer arrays. Consulta la [decisión de diseño sobre el tamaño de Result](docs/decisions/001-result-struct-size.md); no se afirma una velocidad o asignación general para todo el ecosistema.

## Compatibilidad de runtime

- Las bibliotecas de runtime tienen como targets `net8.0`, `net9.0`, `net10.0` y `net11.0`.
- Los seis paquetes de compilación apuntan a `netstandard2.0` y requieren Roslyn 5.12 o posterior (SDK estándar compatible de .NET 11, `11.0.x`). Los SDK estándar anteriores (8, 9 y 10) no seleccionan esos recursos de análisis versionados. La aplicación puede seguir apuntando a .NET 8–10 utilizando SDK 11. Consulta la [matriz de compiladores verificada](docs/compiler-compatibility.md).
- CI publica y ejecuta un sample con trimming en Windows y samples Native AOT en Windows y Linux, que ejercitan las rutas compatibles ([ejemplo de ejecución](https://github.com/sergteje/ResulTus/actions/runs/52021568523)). Para JSON en AOT utiliza la superficie explícita de convertidores `JsonTypeInfo<T>` y metadatos generados; el registro por fábrica es la opción de conveniencia en aplicaciones no AOT. Consulta [serialización](docs/serialization.md). Es evidencia de las rutas ejercitadas, no de todas las aplicaciones o integraciones posibles.

## Guías

Consulta las guías especializadas en el [sitio de documentación](https://sergteje.github.io/ResulTus/), o empieza aquí:

- **Fundamentos:** [Primeros pasos](docs/getting-started.md) · [Conceptos del núcleo](docs/core-concepts.md) · [Operaciones funcionales](docs/functional-operations.md) · [Colecciones](docs/collections.md) · [Gestión de errores](docs/error-handling.md) · [Serialización](docs/serialization.md) · [Uniones y opciones](docs/union.md)
- **Composición de aplicaciones:** [Mapping](docs/mapper.md) · [Mediator](docs/mediator.md) · [Contratos de validación](docs/contracts.md) · [Workflows](docs/workflow.md)
- **Integración y observabilidad:** [Cliente HTTP](docs/httpclient.md) · [Resiliencia](docs/resilience.md) · [Observabilidad](docs/observability.md)
- **Calidad y rendimiento:** [Pruebas](docs/testing.md) · [Rendimiento](docs/performance.md)

## Agent skills

Cada paquete incluye una skill orientada al consumidor en `skills/<skill-name>/SKILL.md` dentro del archivo NuGet. El restore solo la deja en la caché de paquetes; instala explícitamente las skills correspondientes:

```bash
dotnet tool install -g dotnet-package-skills --prerelease
dotnet-package-skills install
```

La herramienta examina las referencias directas y copia las skills relevantes a `.agents/skills/`. Si la herramienta prerelease no está disponible, copia manualmente `~/.nuget/packages/<package-id>/<version>/skills/<skill-name>` a `.agents/skills/<skill-name>`. Consulta [package agent skills](docs/package-skills.md).

## Contribuir

Lee [CONTRIBUTING.md](CONTRIBUTING.md) para conocer los requisitos de SDK 11 y runtime .NET 10, el flujo ODD, las políticas de asignaciones y cobertura, las pruebas, la documentación y las convenciones de commits. La [hoja de ruta de evolución](EVOLUTION.md) recoge el trabajo y las versiones verificadas; las propuestas no son promesas de funcionalidades publicadas.

## Licencia

[MIT](LICENSE) · Código: [sergteje/ResulTus](https://github.com/sergteje/ResulTus).
