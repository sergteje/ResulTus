# ResulTus Ecosystem — Architecture Roadmap

**Estado:** Hoja de ruta maestra del ecosistema (documento vivo). Estado real a 2026-12-24:
25 paquetes publicados en nuget.org (última ola: `ResulTus` 1.8.0, `ResulTus.Extensions` 1.8.0,
`ResulTus.Collections` 1.8.0, `ResulTus.Serialization` 1.8.0, `ResulTus.Validation` 1.8.0,
`ResulTus.Validation.FluentValidation` 1.9.0, `ResulTus.Contracts*` 1.1.0, `ResulTus.AspNetCore`
1.10.0, `ResulTus.HttpClient` 1.8.0, `ResulTus.Logging` 1.9.0, `ResulTus.Diagnostics` 1.10.0,
`ResulTus.Testing` 1.10.0, `ResulTus.Mediator` 1.9.0, `ResulTus.Mediator.SourceGenerators` 1.10.0,
`ResulTus.Resilience*` 1.1.0, `ResulTus.Mapper*` 1.1.0, `ResulTus.SourceGenerators` 1.9.0,
`ResulTus.Analyzers` 1.9.0, `ResulTus.Workflow` 0.2.0 y `ResulTus.Union*` 0.2.0), todos con su
agent skill orientada al consumidor. Este documento describe la visión y las reglas de
evolución; no autoriza por sí mismo a crear paquetes ni funcionalidades: cada incorporación pasa
por los criterios de la sección 16.
**Idioma de trabajo:** el documento se mantiene en español; el código, XML docs, READMEs de paquetes
y artefactos técnicos siguen la convención en inglés del repositorio.

**Hoja de ruta de evolución funcional de los paquetes existentes:** [EVOLUTION.md](EVOLUTION.md). Complementa esta visión con IDs de tareas, dependencias, diseños propuestos, criterios de aceptación y pruebas para los 25 paquetes ya publicados; no inicia nuevos paquetes.

## 1. Visión del ecosistema

ResulTus evolucionará desde una biblioteca de Result Pattern hacia un ecosistema modular de
herramientas y bibliotecas .NET independientes para aplicaciones modernas, eficientes, mantenibles y
basadas en programación funcional:

- Gestión tipada de resultados y errores.
- Composición funcional de operaciones.
- Uniones discriminadas y tipos funcionales.
- Mediator y patrones CQRS.
- Validación declarativa y generación de código.
- Pipelines y workflows funcionales.
- Resiliencia y recuperación de errores.
- Mapping mediante Source Generators.
- Integración con infraestructura y mensajería.
- Diagnósticos y herramientas de desarrollo.

### 1.1. Principios fundamentales

- Core pequeño, estable y eficiente.
- Arquitectura modular con paquetes independientes.
- Integraciones opcionales entre paquetes.
- AOT y trimming como criterios de diseño.
- Evitar reflection y assembly scanning innecesarios en runtime.
- Source Generators para resolver trabajo en compilación.
- Rendimiento medido mediante benchmarks reproducibles.
- Asignaciones mínimas en operaciones habituales.
- APIs coherentes en todo el ecosistema.
- Compatibilidad con .NET 10 y versiones posteriores (el repositorio multi-targetea
  `net8.0;net9.0;net10.0;net11.0`; analizadores/generadores en `netstandard2.0`, Roslyn 5.12 como
  mínimo).
- CancellationToken correctamente propagado.
- Dependencias externas desacopladas.
- Documentación y pruebas obligatorias.
- Versionado SemVer **independiente por paquete** (ver sección 11).
- No incorporar funcionalidades sin justificar su utilidad y coste de mantenimiento.

## 2. Familias oficiales de paquetes

### 2.1. Foundation — Núcleo funcional

| Paquete | Responsabilidad | Estado |
| --- | --- | --- |
| `ResulTus` | Result, Result<T>, Error y operaciones fundamentales | Existente (1.8.0) |
| `ResulTus.Extensions` | Operaciones funcionales y composición | Existente (1.8.0) |
| `ResulTus.Collections` | Operaciones sobre colecciones de resultados | Existente (1.8.0) |
| `ResulTus.Serialization` | Serialización JSON | Existente (1.8.0) |
| `ResulTus.Union` | Union, Either, Option y tipos discriminados | Existente (0.2.0) |
| `ResulTus.Union.SourceGenerators` | Generador `[Union]` con diagnósticos | Existente (0.2.0) |
| `ResulTus.State` | State Monad y ResultState | Futuro |
| `ResulTus.Streams` | Operaciones funcionales sobre IAsyncEnumerable | Futuro |

### 2.2. Application — Construcción de aplicaciones

| Paquete | Responsabilidad | Estado |
| --- | --- | --- |
| `ResulTus.Mediator` | Requests/handlers, behaviors, notifications, streaming, decorators y agregación multi-ensamblado | **Publicado (1.9.0)** |
| `ResulTus.Mediator.SourceGenerators` | Dispatchers, pipelines cerrados, registro DI, diagnósticos `RESULTMED001`–`RESULTMED004` | **Publicado (1.10.0)** |
| `ResulTus.Validation` | `ValidationErrors`/`ValidationIssue`, validación DataAnnotations | Existente (1.8.0) |
| `ResulTus.Validation.FluentValidation` | Adaptador `IValidator<T>` → `Result<T, ValidationErrors>` | Existente (1.9.0) |
| `ResulTus.Contracts` | Contratos y validación declarativa generada y fluida (`ContractValidator<T>`) | Existente (1.1.0) |
| `ResulTus.Contracts.SourceGenerators` | Generador de validadores `[Contract]` con diagnósticos | Existente (1.1.0) |
| `ResulTus.Contracts.Mediator` | Integración opcional Contracts + Mediator | Existente (1.1.0) |
| `ResulTus.Workflow` | Pipelines funcionales y compensaciones | Existente (0.2.0) |
| `ResulTus.Events` | Integración de Domain Events | Futuro |

### 2.3. Infrastructure — Integración y resiliencia

| Paquete | Responsabilidad | Estado |
| --- | --- | --- |
| `ResulTus.AspNetCore` | Integración con ASP.NET Core | Existente (1.10.0) |
| `ResulTus.HttpClient` | Operaciones HTTP integradas con Result | Existente (1.8.0) |
| `ResulTus.Logging` | Logging estructurado | Existente (1.9.0) |
| `ResulTus.Diagnostics` | Diagnósticos y métricas | Existente (1.10.0) |
| `ResulTus.Resilience` | Retry, backoff, timeout, circuit breaker, hedging, rate limiting, telemetría | Existente (1.1.0) |
| `ResulTus.Resilience.DependencyInjection` | Registro DI de políticas Resilience | Existente (1.1.0) |
| `ResulTus.Messaging` | Abstracciones y adaptadores de mensajería | Futuro |
| `ResulTus.Transactions` | Composición transaccional | Futuro |
| `ResulTus.Caching` | Integración de caché con Result | Futuro |

Nota de gobierno: `AGENTS.md` prohíbe capas opinadas (retry, circuit breaker, etc.) hasta que el
owner nombre un uso real repetido. `Resilience` 1.1.0 se implementó y publicó con el uso real
nombrado por el owner: reemplazar Polly y similares en sus proyectos propios.

### 2.4. Developer Experience — Productividad y herramientas

| Paquete | Responsabilidad | Estado |
| --- | --- | --- |
| `ResulTus.Analyzers` | Diagnósticos y reglas de uso | Existente (1.9.0) |
| `ResulTus.SourceGenerators` | Generadores de código (`[ErrorFactory]`) | Existente (1.9.0) |
| `ResulTus.Testing` | Assertions y herramientas de pruebas (resultados y validación de contratos) | Existente (1.10.0) |
| `ResulTus.Mapper` | Mapping mediante generación de código | Existente (1.1.0) |
| `ResulTus.Mapper.SourceGenerators` | Generador incremental de mappers y diagnósticos | Existente (1.1.0) |
| `ResulTus.Benchmarks` | Suite de rendimiento | Existente (proyecto `tests/ResulTus.Benchmarks`, no paquete NuGet) |

La futura línea UnionMapper podrá integrarse en esta familia manteniendo su identidad y ciclo de
publicación propios.

## 3. Arquitectura de dependencias

### 3.1. Regla principal

ResulTus constituye la base del ecosistema. Core no depende de Mediator, Union, Workflow,
infraestructura ni integraciones externas. Los demás paquetes pueden depender de Core cuando lo
necesiten, sin obligar a instalar el resto del ecosistema.

### 3.2. Modelo conceptual

```text
                    ResulTus
                       |
        +--------------+--------------+
        |              |              |
    Foundation     Application    Developer Tools
        |              |              |
     Union          Mediator       Analyzers
     State          Contracts      Generators
     Streams        Workflow       Mapper
                    Events         Testing
        |
   Infrastructure
        |
   Resilience
   Messaging
   Transactions
   Caching
```

Representa familias funcionales, no dependencias obligatorias entre ellas.

### 3.3. Reglas de dependencia

1. Core no depende de otros paquetes del ecosistema.
2. Cada paquete es instalable independientemente cuando tenga sentido.
3. Las integraciones son opcionales.
4. No existen dependencias circulares.
5. Los generadores no introducen dependencias innecesarias en runtime.
6. Los contratos públicos compartidos son estables.
7. Los paquetes de infraestructura no contaminan Core.
8. Las dependencias externas se aíslan en adaptadores.
9. El consumidor instala solo lo que necesita.

### 3.4. Integración híbrida

Paquetes independientes por defecto; combinados ofrecen integraciones especializadas:
Mediator + Contracts (validación), Mediator + Events (eventos de dominio), Result + Resilience
(reintentos), Union + Result (interoperabilidad), Workflow + Mediator, Messaging + Resilience,
Mapper + Union. Las integraciones específicas viven en paquetes o extensiones opcionales.

## 4. Catálogo funcional detallado

### 4.1. ResulTus.Union (prioridad muy alta — publicado 0.2.0)

Tipos algebraicos: `Union<T1,T2>` y variantes, `Either<TLeft,TRight>`, `Option<T>`, `Some`, `None`,
`Map`, `Bind`, `Match`, igualdad/hashing, conversiones, interoperabilidad con `Result`.
Source generator de uniones discriminadas (`[Union]` sobre `partial record`), con constructores,
`Match` exhaustivo cuando sea viable, igualdad, acceso seguro y diagnósticos. `Option` y `Either`
utilizables independientemente, sin dependencia obligatoria de `Result`, sin reflection en runtime,
AOT/trimming, sin boxing innecesario.

**Estado 0.2.0:** implementado y publicado en `ResulTus.Union` y
`ResulTus.Union.SourceGenerators`, con serialización JSON, ruta AOT con `JsonTypeInfo`,
`Option`/`Either`/`Union`, `[Union]` generado y diagnósticos `RESULTUNION001`–`RESULTUNION004`.

### 4.2. ResulTus.Contracts (prioridad muy alta — publicado 1.1.0)

Validación sin reflexión en dos modos: generación declarativa con `[Contract]` y validación fluida
`ContractValidator<T>` con reglas, condiciones, cascadas, reglas anidadas/colecciones, reglas
personalizadas, async, rule sets, plantillas y proveedor de mensajes; ambos modos devuelven
`Result<T, ValidationErrors>`. Integración opcional con Mediator mediante
`ResulTus.Contracts.Mediator` y pruebas con `ResulTus.Testing`. Source generator de validadores con
diagnósticos `RESULTCONTRACT001`–`RESULTCONTRACT008` y generación determinista.

**Estado 1.1.0:** implementado y publicado en `ResulTus.Contracts`,
`ResulTus.Contracts.SourceGenerators` y `ResulTus.Contracts.Mediator`; incluye la superficie fluida
`ContractValidator<T>` de 1.0.0, el adaptador de reglas DI, la composición anidada y la guía de
migración desde FluentValidation. Mantiene la validación independiente de Mediator.

### 4.3. ResulTus.Mediator (prioridad máxima — publicado 1.9.0)

Objetivo: mediator ligero, eficiente y orientado a generación de código.

**Ya implementado y publicado:**
- Requests/responses tipados (`IRequest<T>`, `IRequestHandler<TReq,TRes>`), `ValueTask`.
- `Send<TResponse>` para referencias y `Send<TRequest,TResponse>` para structs sin boxing.
- Pipeline behaviors cerrados/abiertos, orden por `[PipelineBehavior(order)]`, short-circuit,
  cancelación propagada y resultados intactos.
- Notifications (`INotification`, `INotificationHandler<T>`, `INotificationPublisher.Publish`).
- Streaming (`IStreamRequest<T>`, `IStreamRequestHandler<TReq,TRes>`, `IStreamMediator.CreateStream`).
- Decorators (`IHandlerDecorator<TReq,TRes>` + `[HandlerDecorator(order)]`).
- Agregación multi-ensamblado en el composition root por símbolos Roslyn (handlers/behaviors
  públicos referenciados); tipos generados internos para evitar colisiones.
- Registro DI generado (`AddResulTusMediator(IServiceCollection, ServiceLifetime = Scoped)`).
- Diagnósticos `RESULTMED001` (sin handler), `RESULTMED002` (handler duplicado),
  `RESULTMED003` (forma no soportada), `RESULTMED004` (stream sin handler).
- Sin reflection en runtime ni assembly scanning; smoke AOT/trimming; benchmark frente a MediatR
  12.5.0 y Wolverine 7.2.0 (0 B en todas las filas del mediador; corrida única descriptiva).

**Pendiente/futuro:**
- Segunda pasada del benchmark (las medias de tiempo quedaron descriptivas por filas multimodales).
- Integraciones opcionales con Events y ASP.NET Core; la integración con Contracts ya existe en
  `ResulTus.Contracts.Mediator`.
- Evaluar integración con Roslyn 5.13 cuando el SDK/CI lo incorpore (hoy 11.0.101 usa 5.12).

### 4.4. ResulTus.Resilience (prioridad alta — publicado con uso real)

Retry, exponential backoff, timeout, circuit breaker, recuperación, clasificación de errores
reintentables, políticas configurables, `Task`/`ValueTask`, `CancellationToken`, sin dependencia
obligatoria de Polly ni `Microsoft.Extensions.Resilience`. No reintentar cancelaciones del usuario,
distinguir transitorio/permanente, evitar reintentos duplicados, controlar concurrencia,
configuración explícita, medir allocations y overhead. **No se inicia sin un uso real repetido
nombrado por el owner** (regla de `AGENTS.md`).

**Estado 1.1.0:** implementado y publicado en `ResulTus.Resilience` y
`ResulTus.Resilience.DependencyInjection` con el uso real repetido nombrado por el owner
(reemplazar Polly y similares en sus proyectos propios): `ResiliencePolicyBuilder`,
`ResiliencePolicy`, retry con backoff exponencial, timeout por intento, circuit breaker, hedging,
rate limiting, `ResilienceErrors`, clasificación de transitorios,
`ExecuteAsync`/`ExecuteValueTaskAsync`, telemetría in-box y `TimeProvider`. `Recover` sigue
cubriendo fallback.

### 4.5. ResulTus.Workflow (prioridad alta)

Pipelines funcionales, composición de pasos, ejecución secuencial/asíncrona, compensaciones,
recuperación, condiciones, branching, integración con Result y opcional con Mediator. No es un motor
distribuido, no exige almacenamiento persistente ni scheduler propio, no duplica Mediator.

**Estado 0.2.0:** implementado y publicado en `ResulTus.Workflow` con `WorkflowBuilder<TState>`,
`WorkflowBranchBuilder<TState>`, `Workflow<TState>` y `WorkflowError`: pasos secuenciales
síncronos/asíncronos, short-circuit, compensaciones en orden inverso con el último estado exitoso,
`When`/`Branch` anidables, `Recover` terminal, propagación de cancelación y excepciones, sin
dependencia de Mediator (la integración se documenta como patrón en `docs/workflow.md`).

### 4.6. ResulTus.Mapper (prioridad media)

Generación de mappers en compilación: DTO↔entidades, modelos, colecciones, configuración
declarativa, tipos anidados, mapping condicional, tipos Union, diagnósticos Roslyn, incremental,
determinista, AOT, sin reflection en runtime para mappings generados. No obliga a sustituir ni
depende de Mapperly; API independiente.

**Estado 1.1.0:** implementado en `ResulTus.Mapper` (atributos `[Mapper]`, `[MapProperty]`,
`[MapIgnoreSource]`, `[MapIgnoreTarget]`, `[MapCondition]`, `[MapConverter]`) y
`ResulTus.Mapper.SourceGenerators` (generador incremental `netstandard2.0`): métodos parciales de
mapeo, objetos/records/structs con herencia, objetos anidados con reutilización de helpers para
ciclos, flattening de hasta cuatro segmentos y paths punteados en `[MapProperty]`, colecciones,
sets y diccionarios con helpers de loop optimizados, fields públicos, `init`/`required`,
conversiones `enum`/`string`, fuente top-level nullable, condiciones, conversores,
interoperabilidad `Option`/`Either`, diagnósticos `RESULTMAP001`–`RESULTMAP007`, sin reflexión en
runtime; `[Union]` atribuido queda para un conversor manual. Benchmarks medidos frente a Mapster
10.0.16 y código manual (`docs/performance.md`) e inclusión en el smoke AOT. Publicado 1.1.0.

### 4.7. ResulTus.State (prioridad media)

`State` monad, `State<TState,TValue>`, `ResultState`, `Map`, `Bind`, composición de
transformaciones, síncrono/asíncrono cuando aporte, integración con Result y Union. No es un motor
de máquinas de estado.

### 4.8. ResulTus.Streams (prioridad media)

Extensiones sobre `IAsyncEnumerable<T>`: `Map`, `Bind`, `Filter`, `Choose`, `Traverse`, composición
con Result, cancelación, procesamiento controlado y agregaciones. Evitar buffering innecesario,
preservar cancelación, controlar concurrencia y mantener backpressure cuando corresponda.

### 4.9. ResulTus.Events (prioridad media)

Contratos de Domain Events, handlers, despacho, integración opcional con Mediator, publicación,
manejo de errores, integración transaccional. No implementa Event Sourcing/Event Store ni exige
broker; distingue eventos de dominio de mensajes de transporte.

### 4.10. ResulTus.Messaging (prioridad media)

Abstracciones de publicación/consumo, mensajes tipados, integración con Result, errores,
reintentos, adaptadores externos, integración con Events y Resilience. No implementa broker propio,
no impone proveedor, adaptadores desacoplados; no confundir con Mediator.

### 4.11. ResulTus.Transactions (prioridad baja)

Abstracciones transaccionales, commit, rollback, integración con Result, composición, adaptadores e
integración opcional con Workflow. No asume que toda operación pueda revertirse automáticamente.

### 4.12. ResulTus.Caching (prioridad baja)

Abstracciones de caché, operaciones tipadas, expiración, invalidación, políticas, adaptadores e
integración con Resilience. No implementa motor de caché propio.

## 5. Developer Experience y herramientas

### 5.1. ResulTus.Analyzers

Evolucionar reglas: resultados ignorados/no esperados, acceso inseguro, conversión ambigua,
cancelación incorrecta, boxing evitable, patrones simplificables, problemas de rendimiento
estáticos. Minimizar falsos positivos y ofrecer Code Fixes seguros.

### 5.2. ResulTus.SourceGenerators

Mantener generadores especializados publicados (`ErrorFactory`, `Mediator`, `Union`, `Contracts`,
`Mapper`) con una infraestructura técnica compartida cuando se valore.

### 5.3. ResulTus.Generators.Infrastructure (a valorar)

Proyecto interno compartido, no necesariamente publicado. Responsabilidades potenciales:
utilidades Roslyn, análisis de símbolos, gestión de atributos, diagnósticos comunes, generación de
código, namespaces, helpers de incrementalidad y tests compartidos, manteniendo diagnósticos y
lógica de negocio propios en cada generador. **Estado: a valorar**; hoy los generadores son
independientes (`ResulTus.SourceGenerators`, `ResulTus.Mediator.SourceGenerators`,
`ResulTus.Union.SourceGenerators`, `ResulTus.Contracts.SourceGenerators`,
`ResulTus.Mapper.SourceGenerators`).

### 5.4. ResulTus.Testing

Assertions para Result, Result<T>, Result<TSuccess,TError>, Error, operaciones asíncronas y
validación de contratos (`TestValidate`, `ShouldHaveValidationErrorFor`); futuros assertions para
`Union`/`Option`/`Either`, manteniendo independencia de frameworks de test siempre que sea posible.

### 5.5. ResulTus.Benchmarks

Suite reproducible de tiempo, allocations, Gen0/1/2, tamaños, coste de delegados, boxing,
generación de código, comparación con alternativas, sync/async. Evidencia y metodología en
`docs/performance.md`; las métricas se miden y registran con máquina/SDK/configuración, no se citan
de memoria.

## 6. Estructura del repositorio

La estructura objetivo se incorpora progresivamente, sin crear proyectos vacíos. El layout real
actual manda: `src/` con los proyectos publicados y sus `skills/<name>/SKILL.md`, `tests/` con sus
suites, `samples/AotSmoke`, `scripts/` (ApiSnapshot, SnippetGate, SkillGate y verificación de
packs), `docs/`, `odd/` (especificaciones y tareas) y `ResulTus.slnx`; los nuevos paquetes se
añaden a esa estructura cuando superen los criterios de la sección 16.

## 7. Roadmap de desarrollo

### Fase 0 — Consolidación del ecosistema actual (completada hasta 1.7.0)

- Core consolidado; Mediator publicado en 1.7.0 con multi-ensamblado, notifications, streaming y
  decorators; generación de código y diagnósticos revisados; tests, benchmarks iniciales, CI/CD,
  Trusted Publishing y validación de paquetes operativos.
- Pendiente menor: segunda pasada del benchmark del mediador; guía de streaming ya documentada.

### Fase 1 — ResulTus.Union (muy alta)

Implementado y publicado en `0.2.0`: `Union<T1,T2>`, `Either<TLeft,TRight>`, `Option<T>`,
interoperabilidad con Result, igualdad/hashing, serialización JSON con ruta AOT, `[Union]` source
generator con diagnósticos, tests, API snapshot, cobertura, DocFX y documentación.

### Fase 2 — ResulTus.Contracts (muy alta)

Implementado y publicado hasta `1.1.0`: `[Contract]` con atributos `ContractRequired`,
`ContractMinLength`, `ContractMaxLength`, `ContractRange`, `ContractCompare`
(+ `ContractComparison`) y `ContractRule` (+ `IContractRule<T>` / `IAsyncContractRule<T>`);
`ContractValidator<T>` fluido con reglas, condiciones, cascadas, nested/colecciones, custom,
rule sets, plantillas y proveedor de mensajes; `IContractValidator<T>`/`IContractAsyncValidator<T>`
devolviendo `Result<T, ValidationErrors>` reutilizando `ResulTus.Validation`; generador incremental
`ResulTus.Contracts.SourceGenerators` con composición anidada y de colecciones y diagnósticos
`RESULTCONTRACT001`–`RESULTCONTRACT008`; tests, API snapshot, cobertura, DocFX y documentación.
La integración opcional con Mediator se publicó en `ResulTus.Contracts.Mediator` 1.1.0: behavior
genérico autodescubierto por el generador del mediador, mapped failures por request/response,
helpers de registro DI y bridge tipado. La guía de migración desde FluentValidation está en
`docs/contracts-migration.md`; la migración de consumidores queda como seguimiento.

### Fase 3 — ResulTus.Resilience (alta, con uso real)

Implementado y publicado en `1.1.0`: `ResiliencePolicyBuilder`, `ResiliencePolicy`, retry con
backoff exponencial, timeout por intento, circuit breaker, hedging, rate limiting de ventana fija,
`ResilienceErrors`, clasificación de transitorios, `ExecuteAsync`/`ExecuteValueTaskAsync`,
telemetría in-box (`ActivitySource`/`Meter`), `TimeProvider` y registro DI opcional en
`ResulTus.Resilience.DependencyInjection` (solo abstracciones DI de Microsoft). Sin dependencia de
Polly; `Microsoft.Extensions.Resilience` no se usa porque arrastra `Polly.Core`. `Recover` sigue
cubriendo fallback; benchmarks medidos quedan como seguimiento.

### Fase 4 — ResulTus.Workflow (alta)

Implementado y publicado en `0.2.0`: `WorkflowBuilder<TState>`, `WorkflowBranchBuilder<TState>`,
`Workflow<TState>` y `WorkflowError`; pasos secuenciales síncronos/asíncronos, short-circuit,
compensaciones en orden inverso con el último estado exitoso, condiciones y branching anidables,
recuperación terminal, propagación de cancelación y excepciones, tests, API snapshot, cobertura,
DocFX, SnippetGate, README EN/ES y smoke AOT; la integración con Mediator se documenta como patrón.
Benchmarks quedan como seguimiento.

### Fase 5 — ResulTus.Mapper (media)

Implementado y publicado en `1.1.0`: `ResulTus.Mapper` (atributos declarativos) y
`ResulTus.Mapper.SourceGenerators` (generador incremental, determinista, con caché incremental);
métodos `partial` en clases `[Mapper]`, mapping de objetos/records/structs con herencia, anidados
con reutilización de helpers para ciclos, flattening y paths punteados, colecciones/sets/
diccionarios con loops optimizados, fields públicos, `init`/`required`, `enum`/`string`, fuente
nullable, `[MapProperty]`/`MapIgnoreSource`/`MapIgnoreTarget`/`MapCondition`/`[MapConverter]`,
interoperabilidad `Option`/`Either`, diagnósticos `RESULTMAP001`–`RESULTMAP007`, tests, API snapshot,
cobertura, DocFX, SnippetGate, README EN/ES, smoke AOT y benchmarks medidos (`docs/performance.md`).

### Fase 6 — ResulTus.State (media)

State monad, `State<TState,TValue>`, `ResultState`, `Map`/`Bind`, composición, integración con
Result/Union, tests y benchmarks.

### Fase 7 — ResulTus.Streams (media)

Extensiones IAsyncEnumerable, Map/Bind/Filter/Choose/Traverse, integración con Result,
cancelación, buffering/concurrencia, tests y benchmarks.

### Fase 8 — ResulTus.Events (media)

Contratos de Domain Events, handlers, dispatch, integración con Mediator, publicación, integración
transaccional, tests.

### Fase 9 — ResulTus.Messaging (media)

Abstracciones de publicación/consumo, mensajes tipados, Result, Resilience, adaptadores, tests de
integración.

### Fase 10 — Transactions y Caching (baja)

Abstracciones transaccionales (commit/rollback/Result), abstracciones de caché (invalidación,
expiración), adaptadores, tests y benchmarks.

## 8. Estándares de calidad

Todos los paquetes: multi-target del repo (`net8.0`–`net11.0`; Roslyn en `netstandard2.0`),
nullable, AOT/trimming probados donde corresponda, `CancellationToken` propagado, BenchmarkDotNet,
tests unitarios/integración, tests de generadores, XML docs y ejemplos, README/icono/licencia/
metadatos NuGet, CI/CD con build/tests/validación de paquetes, SemVer, documentación en inglés y
paridad de READMEs EN/ES donde aplique.

### 8.1. Rendimiento

Toda afirmación se mide con escenario, runtime, configuración, entrada, camino éxito/error,
calentamiento y herramienta. Distinguir happy/failure, sync/async, cancelación, colecciones y
concurrencia. `docs/performance.md` es la autoridad.

### 8.2. AOT y trimming

Evitar reflexión dinámica, usar `JsonTypeInfo`, pruebas de publicación AOT/trimming, documentar
limitaciones, no declarar compatibilidad sin validación.

### 8.3. Testing

Tests unitarios, límites, nullability, cancelación, concurrencia cuando corresponda, integración,
compilación y generadores; interfaces públicas y efectos observables.

## 9. Estrategia de Source Generators

Arquitectura híbrida: infraestructura técnica compartida (a valorar, ver 5.3) y generadores
especializados (ErrorFactory, Mediator, futuros Union, Contracts, Mapper). No crear un generador
monolítico, no compartir lógica de negocio, diagnósticos independientes, no generar código
innecesario, nombres generados estables, probar incrementalidad y configuraciones distintas.

## 10. Contratos comunes

Errores con Result/Error; cancelación explícita y separada de errores de negocio; `Task`/`ValueTask`
según medición; nullability explícita; excepciones para situaciones excepcionales o contratos que
las requieran; logging/métricas opcionales sin obligar a proveedores de observabilidad.

## 11. Estrategia de publicación NuGet

### 11.1. Versionado — SemVer independiente por paquete

**Decisión firme:** cada paquete tendrá su propio ciclo SemVer independiente. Ejemplo ilustrativo:

| Paquete | Versión |
| --- | --- |
| ResulTus | 2.0.0 |
| ResulTus.Mediator | 1.0.0 |
| ResulTus.Union | 1.0.0 |
| ResulTus.Contracts | 1.0.0 |
| ResulTus.Resilience | 1.0.0 |

La estrategia objetivo y obligatoria es el versionado independiente por paquete; cada paquete
declara su `<Version>` y su `PackageValidationBaselineVersion` en su csproj, tiene su changelog en
`src/<Package>/CHANGELOG.md` y se publica con un tag `<PackageId>-v<Version>`. Las versiones de los
demás paquetes no se mueven cuando se publica uno.

### 11.2. Reglas de publicación

Versionado independiente; release notes por paquete; dependencias compatibles declaradas;
prereleases para funcionalidades nuevas; validación de paquetes antes de publicar; compatibilidad
hacia atrás documentada; publicaciones coordinadas cuando existan cambios relacionados; símbolos y
procedencia cuando corresponda. Publicación en nuget.org mediante Trusted Publishing (OIDC) y
mirror a GitHub Packages.

### 11.3. CI/CD

Build, tests, package validation, validación de versiones, generación de NuGet, documentación,
publicación controlada y validación de artefactos; validaciones selectivas por paquete cuando el
versionado independiente esté operativo.

## 12. Documentación oficial

Cada paquete documenta objetivo, casos de uso, instalación, API pública, ejemplos, dependencias,
limitaciones, rendimiento, compatibilidad y migración. Documentos de arquitectura, guías y
performance viven en `docs/` (hoy plano, sin forzar subdirectorios hasta que aporten) y la
especificación viva en `odd/`. `ECOSYSTEM.md` es el documento maestro de la visión del ecosistema.

## 13. Ejemplos oficiales

Proyectos de ejemplo (Basic, VerticalSlice, Functional, Resilience, FullApplication) cuando
corresponda; compilables y actualizados. Hoy existe `samples/AotSmoke` como prueba de trimming/AOT.

## 14. Límites del ecosistema

ResulTus no pretende construir: ORM propio, DI container propio, framework web propio, broker de
mensajes propio, Event Store, motor de workflows distribuido, sistema de reflexión automática,
sustituto obligatorio de Mapperly ni de Polly (interoperabilidad opcional).

## 15. Prioridades estratégicas

| Orden | Proyecto | Prioridad |
| --- | --- | --- |
| 1 | Mediator | Máxima — publicado 1.9.0; evoluciona con uso real |
| 2 | Union | Muy alta — implementado y publicado 0.2.0 |
| 3 | Contracts | Muy alta — implementado y publicado 1.1.0 (incluye validación fluida 1.0.0) |
| 4 | Resilience | Alta — implementado y publicado 1.1.0 con uso real nombrado |
| 5 | Workflow | Alta — implementado y publicado 0.2.0 |
| 6 | Mapper | Media — implementado y publicado 1.1.0 |
| 7 | State | Media |
| 8 | Streams | Media |
| 9 | Events | Media |
| 10 | Messaging | Media |
| 11 | Transactions | Baja |
| 12 | Caching | Baja |

## 16. Criterios para aprobar nuevos paquetes

Antes de comenzar un nuevo paquete: ¿resuelve un problema real?, ¿responsabilidad diferenciada?,
¿implementable sin contaminar Core?, ¿justifica su coste de mantenimiento?, ¿aporta valor frente a
alternativas?, ¿diseñable AOT?, ¿API pública suficientemente definida?, ¿escenarios de prueba
identificables?, ¿puede demostrar sus afirmaciones de rendimiento?, ¿estrategia de publicación y
documentación? Si no se justifica, no entra al catálogo oficial.

## 17. Decisiones arquitectónicas

| Decisión | Propuesta |
| --- | --- |
| Filosofía | Modular híbrida |
| Core | Independiente y pequeño |
| Integraciones | Opcionales |
| Source Generators | Generadores especializados; infraestructura común **a valorar** |
| Publicación | **SemVer independiente por paquete** (decidido), releases coordinadas cuando convenga |
| Framework principal | Multi-target del repo (`net8.0`–`net11.0`); Roslyn 5.12 en `netstandard2.0` |
| Evolución | Compatibilidad hacia adelante y atrás documentada |
| Arquitectura | Un repositorio, múltiples paquetes NuGet |
| Rendimiento | BenchmarkDotNet y mediciones reproducibles |
| Generación | Código directo en compilación, sin reflexión en runtime |
| Documentación | `ECOSYSTEM.md` como documento maestro |

## 18. Plan de ejecución

1. Habilitador previo: SemVer independiente por paquete (versión/baseline por csproj, changelog por
   paquete, tag `<PackageId>-v<Version>`, release workflow selectivo). Completado; los 25 paquetes
   usan versión/baseline/changelog/tag independientes y cada uno incluye su agent skill.
2. Fase 1 — `ResulTus.Union`; Fase 2 — `ResulTus.Contracts` (delimitando con Validation/
   FluentValidation); Fase 3 — `ResulTus.Resilience` solo con uso real repetido nombrado por el
   owner; después Workflow, Mapper, State, Streams, Events, Messaging, Transactions y Caching en el
   orden de prioridades.
3. Cada paquete entra con un ODD task (`odd/tasks/<paquete>.md`): spec y no-goals, API, cancelación,
   AOT, tests, benchmarks si hace afirmaciones de rendimiento, API snapshot, cobertura, DocFX,
   SnippetGate y READMEs; luego release independiente.
4. `Generators.Infrastructure` se evalúa al llegar a Union/Contracts/Mapper: extraer solo si la
   duplicación real lo justifica.

## 19. Criterio final de producto

ResulTus debe crecer como un ecosistema coherente: cada paquete resuelve una necesidad concreta,
mantiene responsabilidad clara, es independiente cuando tiene sentido, se integra sin acoplamiento
obligatorio, tiene tests, documentación, rendimiento demostrado, compatibilidad y justificación a
largo plazo. No se busca el mayor número de paquetes, sino herramientas realmente útiles que
funcionen bien juntas.
