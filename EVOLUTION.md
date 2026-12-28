# ResulTus — Hoja de ruta de evolución funcional de los paquetes existentes

> Documento vivo de planificación. Fecha de referencia: 25-12-2026. Base de análisis: [main @ da85a8e](https://github.com/sergteje/ResulTus/tree/da85a8ee74aee090c960d54d8de59695a2bee41a). Estado de todas las tareas: propuestas pendientes de aprobación/ejecución, salvo cuando se registre otra cosa en el seguimiento. No representan defectos confirmados ni funcionalidades ya implementadas.

## 1. Objetivo y alcance

Evolucionar los **25 paquetes publicados** de ResulTus sin añadir nuevos NuGets en esta hoja de ruta. Priorizar la utilidad real, la composición funcional, la integración opcional y la calidad en aplicaciones .NET, usando el futuro ERP de Arquitectura como consumidor de referencia (sin acoplar ninguna API de ResulTus al ERP).

Este documento complementa [ECOSYSTEM.md](ECOSYSTEM.md), que mantiene la visión de largo plazo y el catálogo de posibles nuevos paquetes. Las funcionalidades aquí propuestas pertenecen únicamente al catálogo actual. El documento no autoriza por sí solo el inicio de todos los desarrollos. El propietario aprobará cada bloque y sus decisiones abiertas; cada bloque se materializará en issues y PR independientes siguiendo ODD.

**Principios no negociables:**

- Core pequeño e independiente. No añadir ORM, DI, HTTP, reglas de negocio, logging ni maquinaria de resiliencia al Core; no introducir dependencias circulares.
- Mantener la semántica de `Result`, `Result<T>`, `Result<TSuccess,TError>` y `Error`, incluidos los estados por defecto y los contratos de nulabilidad existentes. Cancelación es control de flujo; no convertir `OperationCanceledException` en error de negocio. No ocultar excepciones de programación.
- Mantener los TFM establecidos por el repositorio (net8.0, net9.0, net10.0, net11.0) y los compiladores efectivamente soportados; proyectos Roslyn netstandard2.0 y versión mínima indicada por el inventario de compatibilidad. Comprobar la matriz real antes de cada entrega.
- Los generadores deben emitir C# determinista, incremental cuando corresponda, con diagnósticos accionables, sin reflexión en runtime; preservar aridad, tipos anidados, escapes, restricciones, nulabilidad y la identidad de cada miembro. No rebajar ni ocultar diagnósticos existentes.
- No introducir APIs de compatibilidad rota por accidente. Añadir miembros a interfaces públicas existentes es breaking; preferir una nueva interfaz optativa cuando se amplíen capacidades. No cambiar defaults, ordering, formato de wire o política de errores de manera silenciosa.
- No convertir ResulTus en un framework opinado. Configuración de políticas, concurrencia, publicación de mensajes, mapping de infraestructura y validación de negocio deben ser explícitos.
- No afirmar mejoras de tiempo, asignaciones o AOT sin medición y pruebas. Las operaciones no materializantes de Core conservan su regla dura de 0 B en ambos caminos; el resto debe medir su coste y justificar toda asignación nueva.
- No crear dependencias obligatorias de FluentValidation, OpenTelemetry o brokers en módulos no destinados a ello. Mapper será agnóstico respecto al acceso a datos: sus expresiones se generan y verifican exclusivamente con APIs estándar de .NET, sin integrar ni probar ORM alguno.
- Los nombres y firmas que se muestran en este documento son **propuestas de diseño**, no contrato público existente. Cada issue debe cerrar las decisiones abiertas antes de congelar API. Los ejemplos de firmas usan pseudo-C# (fences text), no snippets anunciados como compilables.

### 1.1 Cómo se utilizará el backlog

Cada identificador EVO es estable. No renumerar al insertar tareas; marcar una tarea descartada con justificación. Crear una issue por EVO o por subunidad claramente delimitada. Enlazar issue, PR, commit, test de aceptación y release; nunca marcar una tarea como completada solamente porque su PR se haya abierto.

Estados: `Propuesta` → `Aprobada` → `En desarrollo` → `PR abierta` → `Validada` → `Integrada` → `Publicada` (si modifica paquetes) o `Cerrada` (tooling). Para tareas condicionadas usar `En espera de caso de uso`; las alternativas rechazadas quedan `Descartadas`. La prioridad P0/P1/P2/P3 es estratégica, no la gravedad de un defecto.

- **P0:** prerrequisitos de entrega y compatibilidad.
- **P1:** funcionalidades de mayor utilidad e impacto en consumidores.
- **P2:** integración y ampliaciones coherentes, después de las bases.
- **P3:** exploración medida, sin compromiso de añadir API.

## 2. Estado inicial verificable

La tabla refleja el valor `Version` en los csproj de la referencia indicada, no una promesa permanente de la última release. Consultar NuGet y tags antes de iniciar cada cambio. Las dos PR de la quinta auditoría [#209](https://github.com/sergteje/ResulTus/pull/209) y [#208](https://github.com/sergteje/ResulTus/pull/208) son prerrequisitos, no parte del nuevo alcance funcional.

| Paquete | Version | Baseline declarada |
|---|---:|---:|
| ResulTus.Analyzers | 1.9.0 | 1.9.0 |
| ResulTus.AspNetCore | 1.11.1 | 1.11.0 |
| ResulTus.Collections | 1.8.1 | 1.8.0 |
| ResulTus.Contracts.Mediator | 1.1.1 | 1.1.0 |
| ResulTus.Contracts.SourceGenerators | 1.1.1 | — |
| ResulTus.Contracts | 1.1.1 | 1.1.0 |
| ResulTus.Diagnostics | 1.11.1 | 1.11.0 |
| ResulTus.Extensions | 1.8.0 | 1.8.0 |
| ResulTus.HttpClient | 1.9.2 | 1.9.0 |
| ResulTus.Logging | 1.10.0 | 1.10.0 |
| ResulTus.Mapper.SourceGenerators | 1.1.2 | — |
| ResulTus.Mapper | 1.1.1 | 1.1.0 |
| ResulTus.Mediator.SourceGenerators | 1.10.2 | 1.10.0 |
| ResulTus.Mediator | 1.9.0 | 1.9.0 |
| ResulTus.Resilience.DependencyInjection | 1.1.0 | 1.1.0 |
| ResulTus.Resilience | 1.1.5 | 1.1.0 |
| ResulTus.Serialization | 1.9.1 | 1.9.0 |
| ResulTus.SourceGenerators | 1.9.2 | 1.9.0 |
| ResulTus.Testing | 1.10.1 | 1.10.0 |
| ResulTus.Union.SourceGenerators | 0.2.2 | — |
| ResulTus.Union | 0.2.1 | 0.2.0 |
| ResulTus.Validation.FluentValidation | 1.9.0 | 1.9.0 |
| ResulTus.Validation | 1.8.0 | 1.8.0 |
| ResulTus.Workflow | 0.3.1 | 0.3.0 |
| ResulTus | 1.8.0 | 1.8.0 |

La columna Baseline es la propiedad declarada; un guion significa que no aparece en ese csproj, no que la compatibilidad del generador esté sin pruebas. Las versiones no son objetivos de release: SemVer se decide al diseñar cada incremento.

## 3. Secuencia de implementación, dependencias y entregables

Los grupos se ordenan por preparación e impacto. Los IDs de la tabla enlazan con especificaciones funcionales de la sección 5. No iniciar dos cambios que modifiquen la misma superficie en paralelo sin acordar su base. Cada fase puede entregarse en varias releases independientes y una tarea con dependencias no se considera lista hasta que las dependencias estén integradas (y publicadas cuando el consumidor requiera esa versión).

| Fase | Prioridad | Trabajo y orden interno | Entregable / condición de salida |
|---|---|---|---|
| 0 — Base | P0 | [EVO-000](#evo-000) | Cerrar auditoría pendiente, CI verde y baseline fijada. |
| 1 — Mapping | P1 | [EVO-101](#evo-101) → [EVO-102](#evo-102) → [EVO-103](#evo-103); [EVO-104](#evo-104) tras EVO-101, y EVO-605 si se mapean uniones generadas | DTO de lectura, actualización in-place y proyecciones LINQ agnósticas; comparar consumidor real con mapping manual. |
| 2 — Mediator | P1 | [EVO-201](#evo-201) → [EVO-202](#evo-202) → [EVO-203](#evo-203); [EVO-204](#evo-204) luego de 201–203 | Composición modular, pipelines diferenciados y publicación explícita sin scanning. |
| 3 — Validación | P1 | [EVO-301](#evo-301) → [EVO-302](#evo-302) → [EVO-303](#evo-303) → [EVO-304](#evo-304); [EVO-305](#evo-305) después de 301/302 | Misma semántica entre contratos generados, fluidos, adaptador externo y Mediator; integración sin romper validadores actuales. |
| 4 — Operaciones masivas y workflow | P1 | [EVO-401](#evo-401) → [EVO-402](#evo-402) → [EVO-403](#evo-403); [EVO-404](#evo-404) → [EVO-405](#evo-405) | Importaciones acotadas con incidencias por fila; ejecución de procesos determinista y compensaciones seguras. |
| 5 — Resiliencia e infraestructura | P1 | [EVO-501](#evo-501) → [EVO-502](#evo-502) → [EVO-503](#evo-503) → [EVO-504](#evo-504); [EVO-505](#evo-505) → [EVO-506](#evo-506) | Límites de concurrencia y presupuesto de tiempo controlados, HTTP en streaming y APIs documentadas. Exige uso real repetido. |
| 6 — Foundation | P2 | [EVO-601](#evo-601) → [EVO-602](#evo-602); [EVO-603](#evo-603) → [EVO-604](#evo-604) → [EVO-605](#evo-605); [EVO-606](#evo-606) después de 604/605 si se introduce interop nativa | Core preservado, operadores útiles, compatibilidad wire y uniones expresivas. |
| 7 — Experiencia de desarrollo y observabilidad | P2 | [EVO-701](#evo-701) → [EVO-702](#evo-702) → [EVO-703](#evo-703); [EVO-704](#evo-704) → [EVO-705](#evo-705); [EVO-706](#evo-706) tras 301; [EVO-707](#evo-707) tras evidencias de duplicación | Code fixes, diagnósticos fiables, catálogo de errores y observabilidad segura. Se permiten subentregas anticipadas si una fase las necesita. |

### 3.1 Cobertura de los 25 paquetes

| Paquete | IDs primarios / relacionados |
|---|---|
| ResulTus | EVO-601, 602 |
| ResulTus.Extensions | EVO-602 |
| ResulTus.Collections | EVO-401, 402, 403 |
| ResulTus.Serialization | EVO-603 |
| ResulTus.Union | EVO-604, 606, 603 |
| ResulTus.Union.SourceGenerators | EVO-605, 606 |
| ResulTus.Mapper | EVO-101, 102, 103, 104 |
| ResulTus.Mapper.SourceGenerators | EVO-101, 102, 103, 104 |
| ResulTus.Mediator | EVO-201, 202, 203, 204 |
| ResulTus.Mediator.SourceGenerators | EVO-201, 202, 203, 204 |
| ResulTus.Contracts | EVO-301, 302, 303 |
| ResulTus.Contracts.SourceGenerators | EVO-302, 303, 707 |
| ResulTus.Contracts.Mediator | EVO-304 |
| ResulTus.Validation | EVO-301 |
| ResulTus.Validation.FluentValidation | EVO-305 |
| ResulTus.Workflow | EVO-404, 405 |
| ResulTus.Resilience | EVO-501, 502, 503 |
| ResulTus.Resilience.DependencyInjection | EVO-504 |
| ResulTus.HttpClient | EVO-505 |
| ResulTus.AspNetCore | EVO-506 |
| ResulTus.Analyzers | EVO-701, 702 |
| ResulTus.SourceGenerators | EVO-703, 707 |
| ResulTus.Logging | EVO-704 |
| ResulTus.Diagnostics | EVO-705 |
| ResulTus.Testing | EVO-706 |

## 4. Definición operativa de listos y terminados

### 4.1 Antes de implementar (Definition of Ready)

1. Verificar el árbol actual, contratos públicos, README de los paquetes y sus tests. Repetir el escenario en un consumidor o en un harness; no duplicar funcionalidad que ya se haya integrado después de la fecha de esta hoja.
2. Abrir la issue con ID EVO, objetivo, escenario real, API propuesta, límites, comportamiento de éxito/fallo/cancelación y dependencias. Documentar la decisión si hay más de una opción. No crear un paquete nuevo bajo este documento.
3. Crear `odd/tasks/evo-xxx-<feature>.md` siguiendo AGENTS.md: requisitos S# con citas exactas del propietario, tareas con ruta/estado/commit y log L1 de petición literal. Establecer qué entra y qué no entra. Registrar la decisión de API y los cambios potencialmente breaking.
4. Redactar las pruebas de aceptación antes del código nuevo: positivo, negativo, valor límite, comportamiento heredado; tests de cancelación cuando haya await, propiedad algebraica cuando haya operadores, y Roslyn diagnostics/consumer compilation para generadores. Reusar harnesses/fakes/TimeProvider.
5. Declarar una baseline reproducible de rendimiento cuando cambie el hot path; seleccionar solo filas de benchmark afectadas. No convertir una posible optimización en promesa hasta tener evidencia.
6. La PR no debe incluir versiones o publicación de paquetes ajenos, ni mergear otras tareas por comodidad.

### 4.2 Implementación y pruebas obligatorias (Definition of Done)

- Compilar en Release con cero warnings y errores: `dotnet build ResulTus.slnx -c Release`.
- Tests dirigidos en los proyectos afectados, posteriormente `dotnet test ResulTus.slnx -c Release --no-build`; validar los cuatro TFM de la matriz. No ejecutar BenchmarkDotNet como parte del test normal.
- Gate de cobertura por módulo igual o superior a 90% de líneas en el TFM que fije la CI; no usar la cobertura como sustituto de probar los contratos. En generadores/analyzers, el harness debe compilar el resultado cuando corresponda y probar diagnósticos positivos/negativos e incrementalidad.
- Validar `dotnet run --project scripts/SnippetGate -c Release` y `dotnet run --project scripts/SkillGate -c Release` conforme a CI. DocFX verde; actualizar README de los paquetes, guía y agent skill relacionada. Si cambia un ejemplo raíz, mantener paridad README.md/README.es.md.
- En cambios de API pública, regenerar las snapshots conscientemente con `dotnet run --project scripts/ApiSnapshot -- --write` y comprobar con `dotnet run --project scripts/ApiSnapshot -- --check`. Revisar el diff, no aceptarlo de forma automática. Los generadores se verifican por sus contratos de atributos, código generado, diagnósticos y consumidor empaquetado.
- CI Native AOT/trimming en los sistemas y escenarios soportados; ampliar AotSmoke cuando una ruta nueva lo requiera. Los gateways de consumidor deben probar el .nupkg y no solo referencias de proyecto. Verificar cancelación y liberación de recursos por éxito, fallo, excepción y cancelación.
- Si se hacen afirmaciones de rendimiento, benchmark reproducible con la configuración del repositorio, mismo hardware y entrada; filas precisas, allocations en ambos caminos, varias mediciones conforme a docs/performance.md. Documentar regresiones y decidir si se aceptan. No prometer cero asignaciones en operaciones materializantes o concurrentes.
- PR pequeña y revisable: tests, código, documentación, snapshots y changelog coherentes. CI/dependency review verdes, sin conflictos y con los requisitos S# trazados. Merge y publicación requieren decisión del propietario.

### 4.3 Release y compatibilidad

Aplicar [odd/specs/versioning.md](odd/specs/versioning.md). Para paquetes 1.x: API añadida → minor; corrección compatible → patch; ruptura → major y deprecación previa conforme a política. Una API nueva que requiera un generador actualizado debe indicar una combinación de versiones compatible y probar tanto la versión antigua permitida como el nuevo conjunto. Para 0.x, los patches mantienen la superficie; un minor incompatible requiere aprobación explícita, changelog Breaking y la transición de baseline establecida. No relajar PackageValidation global ni cambiar una identidad NuGet ya publicada. La versión concreta se decide en la PR de release, nunca se reserva aquí.

Registrar la versión/tag, ejecutar comprobaciones de release y consumir la versión exacta desde NuGet.org con caché vacía según el workflow. Tras minor/major, actualizar la baseline en cambio independiente después de la publicación pública verificada. Si no se puede ejecutar una comprobación, registrar el bloqueo y mantener la tarea sin validar.

## 5. Especificaciones de tareas

Cada ficha tiene cinco piezas: situación, alcance/API, implementación, pruebas/aceptación y límites. Las firmas de ejemplo son deliberadamente conceptuales; fijarlas después de revisar los contratos y la resolución de overloads.

<a id="evo-000"></a>
### EVO-000 — Cierre de auditoría y congelación de referencia (P0)

**Estado:** propuesta; prerequisito para todas las fases. **Paquetes:** SourceGenerators y tooling de API.

- Comprobar [#209](https://github.com/sergteje/ResulTus/pull/209) y [#208](https://github.com/sergteje/ResulTus/pull/208), sus tests nuevos y el estado de main. No repetir auditorías generales como requisito de cada tarea.
- Una vez aprobadas e integradas, comprobar CI de main, identificar el commit de referencia, actualizar solamente el paquete que deba publicarse y verificar su release. Registrar los issues ya cerrados, versiones y baseline. No reutilizar la fecha/commit de este documento como prueba de estado futuro.
- **Aceptación:** compilación/tests/gates aprobados y los casos de aceptación de ambas PR confirmados en CI; test de consumidor público exacto para cualquier paquete publicado; ninguna PR pendiente bloquea el bloque que se vaya a implementar.

---

## Fase 1 — Mapping: productividad de DTO y persistencia sin reflection

<a id="evo-101"></a>
### EVO-101 — Mapping hacia una instancia existente (P1)

**Paquetes:** Mapper y Mapper.SourceGenerators. **Situación:** mapping por métodos parciales que construyen un objetivo; ya cubre campos públicos, colecciones, ciclos soportados, condiciones y conversores. Falta la actualización explícita de una instancia.

**Alcance:** permitir firmas conceptuales `void Update(Source input, Target target)` y/o `Target Update(Source input, Target target)` que devuelvan la misma instancia; solo una forma en MVP si reduce complejidad. Los atributos existentes conservan semántica. En lugar de escribir todos los miembros, aplicar mapeo solo sobre miembros permitidos; ofrecer configuración explícita de null (asignar vs omitir); por defecto el null se asigna si el destino lo admite. No hacer autodetección implícita de DTO parcial: ausente y null son diferentes y la distinción debe ser explícita en EVO-103.

**Implementación:**
1. Extender reconocimiento de métodos en MapperExtraction/MapperModel para dos parámetros (origen/destino); verificar tipo de retorno y ref-kind. Rechazar instancia destino null; definir comportamiento de struct por separado y excluirlo del MVP para no perder la actualización por copia.
2. Reutilizar el plan de miembros existente; no generar constructor para el objetivo raíz. Limitar escritura a setter/field público mutables; diagnosticar intento explícito de escribir init-only o readonly. No cambiar el comportamiento de métodos de creación.
3. Preservar identidad de la raíz; en MVP, sustituir miembros anidados mapeables mediante el mecanismo existente, sin merge implícito de colecciones, sin claves inferidas y sin llamar a setters de exclusiones. Registrar en el plan qué miembro se lee/escribe.
4. Emitir el método con tipos plenamente cualificados y diagnósticos específicos cuando el mapping no pueda representarse.

**Aceptación:** prueba de referencia idéntica (ReferenceEquals), exclusión de un Id, actualización de campos/propiedades, condición falsa (destino intacto), null permitido/prohibido, destino null, miembro init-only solicitado, colecciones y estructura anidada. Compilar sample Create + Update juntos, consumidor AOT, benchmark actualización vs código manual sin crear objeto raíz. Ninguna asignación extra sin justificación en la variante directa.

<a id="evo-102"></a>
### EVO-102 — Proyecciones LINQ independientes del proveedor (P1)

**Paquetes:** Mapper y Mapper.SourceGenerators. **Depende:** EVO-101. **Alcance:** proyección opt-in declarada en método parcial o atributo, por ejemplo `Expression<Func<TEntity,TDto>> Projection()`; el consumidor usa `query.Select(Mapper.Projection())`. Se puede añadir helper ProjectTo si reutiliza esa expresión mediante IQueryable<T> estándar. La API exacta debe congelarse en la issue. No ejecutar Compile(), Invoke(), AsEnumerable() ni materializar la consulta al crearla.

**Implementación:**
1. Separar plan de mapping de emisión para generar tanto C# directo como expresión. MVP limitado a parámetros, accesos a miembros, conversiones simples, constructor/inicializador, comparación/condición estructural y flattening con null explícito. No reutilizar helpers de bucles, conversores arbitrarios o ciclos en expresión.
2. Validar propiedades get/set/init, constructor, nulabilidad, conversiones y accesos anidados. Generar diagnóstico claro si una característica no es representable o no garantiza una expresión estructural; ofrecer código manual/convertidor explícito, no fallback a cliente.
3. Verificar con IQueryable<T> estándar (LINQ to Objects y un proveedor de prueba controlado que capture el árbol sin materializarlo): inspeccionar tipos de nodos, ejecutar la proyección en memoria, cubrir null, orden y filtros antes/después de Select, y comprobar que la expresión no lee miembros excluidos como Secret. No prometer traducción a SQL, número de columnas recuperadas ni comportamiento de proveedores externos.
4. Estudiar caché de expresiones estáticas solo si es segura para configuración y genéricos; la expresión no deberá capturar estado accidental. Probar construcción en ruta Native AOT si se anuncia; no prometer AOT de proveedores externos.

**Aceptación:** prueba de forma de árbol de expresión sin Invoke/Compile; resultado equivalente a mapping manual, árbol expresivo sin accesos a miembros excluidos ni ejecución anticipada, diagnóstico negativo del convertidor no representable. Documentar matriz de formas LINQ soportadas, sin prometer traducción externa. Medir ejecución en memoria y creación de expresión separadas.

<a id="evo-103"></a>
### EVO-103 — Políticas de mapping, perfiles y mapeo inverso explícito (P1)

**Paquetes:** Mapper y Mapper.SourceGenerators. **Depende:** 101 y 102. **Alcance:** configuración declarativa por método/tipo, política de unmapped target, null y mapping bidireccional únicamente explícito; opcional soporte de DTO parcial con Option/presencia explícita después de acordar el modelo (sin introducir referencia obligatoria a Union).

**Implementación:** definir precedencia (configuración de método > tipo > default actual), detectar conflicto de atributos e ignorados; generator normaliza configuración y la incorpora a la clave incremental. Añadir diagnósticos de miembros destino requeridos sin asignar y source omitido opcional; excluir por defecto ambos diagnósticos nuevos de severidad que rompa consumidores existentes, habilitar strict per mapper. Para mapping inverso generar un método separado: una conversión no invertible o paths ambiguos requieren configuración explícita. No cambiar las conversiones string/enum actuales; los nuevos null policies no cambian defaults del camino existente. DTO parcial: solo actualizar un miembro si está presente; null explícito debe poder borrar el valor si es válido.

**Aceptación:** dos mappers con perfiles diferentes sin contaminarse; pruebas de precedencia, empate/conflicto, members required/ignored, ida/vuelta simétrica y transformación no invertible; patch ausente/null/valor. Comparar snapshots/diagnósticos y versiones compatibles de atributos/generador. Mantener mappers existentes sin nuevos warnings por defecto.

<a id="evo-104"></a>
### EVO-104 — Mapping fallible y uniones discriminadas (P2)

**Paquetes:** Mapper y Mapper.SourceGenerators. **Depende:** EVO-101; la parte de unions generadas depende del contrato elegido por EVO-605.

**Alcance:** opt-in de método que retorna `Result<TTarget,TError>` o `Result<TTarget>` cuando conversores fallibles existen; mapping de variantes Union solo si el consumidor referencia los tipos correspondientes y declara su correspondencia. No envolver excepciones arbitrarias ni cambiar los métodos que hoy lanzan.

**Implementación:** reconocer conversor tipado que devuelve Result, verificar compatibilidad de TError, componer short-circuit preservando primer error y evaluación única; diagnóstico de conversores ambiguos/errores incompatibles, conservar camino directo sin coste adicional. MVP solo creación de destino, no actualización fallible parcialmente mutada (dejar atomicidad para especificación aparte); construir destino después de conversiones exitosas. Para Union enumerar variantes accesibles y exigir mapeo exhaustivo, sin reflexionar; usar Match o discriminación generada existente según API. Política para variantes desconocidas: diagnóstico a compilación, no fallback silencioso.

**Aceptación:** éxito/primer error, orden de evaluación, conversor posterior no ejecutado, excepción original propagada, fuente nullable, tipo de error distinto, prueba de cada variante y variante ausente. Caso sin referencia a Union sigue compilando. Benchmark de éxito/fallo y AOT del camino soportado.

---

## Fase 2 — Mediator: modularidad, workflows de solicitudes y notificaciones

<a id="evo-201"></a>
### EVO-201 — Selección de módulos en la composición generada (P1)

**Paquetes:** Mediator y Mediator.SourceGenerators. **Situación:** el generador agrega handlers/behaviors públicos desde assemblies referenciados; registro interno por assembly. **Objetivo:** elegir módulos en el composition root sin assembly scanning.

**API propuesta:** atributo de módulo sobre componentes o assembly y opt-in del composition root para incluir/excluir marcadores tipados. El registro automático de hoy sigue siendo default; un único composition root por ensamblado en MVP.

**Implementación:** modelar módulo mediante símbolo y metadata estable, construir lista determinista de incluidos/excluidos antes de resolver handlers; conservar cierre de genéricos, restricciones, decorators, notification y stream handlers. Diferenciar diagnóstico por handler ausente en módulo seleccionado y por handler excluido deliberadamente; duplicados dentro de la selección siguen siendo error. Generar registro DI solo de componentes activos usando TryAdd y el lifetime declarado. Evitar referencias a tipos no accesibles de otros assemblies.

**Aceptación:** tres proyectos de consumidor (dos módulos y root), inclusión de uno, inclusión de ambos, exclusión, colisión de handlers, módulo vacío, referencias transitivas según contrato. Comprobar que un servicio excluido no se registra ni se construye, y que dispatcher de módulo incluido funciona sin reflection, con AOT/trimming. Sin cambios en consumidor que no seleccione módulos.

<a id="evo-202"></a>
### EVO-202 — Pipelines selectivos y genéricos adicionales (P1)

**Paquetes:** Mediator y Mediator.SourceGenerators. **Depende:** EVO-201. **Situación:** behaviors/decorators abiertos/cerrados, orden y constraints existentes. **Alcance:** filtros por marker/request/atributo semántico, no predicados dinámicos que requieran reflection en dispatch; ampliar solo formas genéricas justificadas por un ejemplo que no pueda expresarse hoy.

**Implementación:** crear matriz de elegibilidad por request/response en extracción Roslyn (atributos de inclusión/exclusión, orden y restricciones actuales), filtro antes de generar la cadena; regenerar solo planes afectados por cambios de atributos; conservar tie-break ordinal. Usar interfaz opt-in nueva si se necesitan semánticas distintas; no añadir miembro obligatorio a IPipelineBehavior. Para formas genéricas nuevas, diseñar unificación de tipos que compruebe sustitución y constraints sin inferencias ambiguas; reportar predicado contradictorio o componente no soportado.

**Aceptación:** requests con/sin marcador, orden de dos filtros, short-circuit, error/cancelación sin conversión, open generic compatible/incompatible, decorator interno y handler único. Test de que no se construye un behavior excluido; compile-test de dos assemblies. Medir dispatch sync/async y allocations comparado con baseline Mediator.

<a id="evo-203"></a>
### EVO-203 — Pipeline de streaming (P1)

**Paquetes:** Mediator y Mediator.SourceGenerators. **Depende:** 202. **Alcance:** nueva interfaz opt-in `IStreamPipelineBehavior<TRequest,TResponse>` y delegate que devuelva `IAsyncEnumerable<TResponse>`; no cambiar IStreamMediator.CreateStream existente ni asumir que Result envuelve todo stream.

**Implementación:** generar cierre y orden de stream behaviors como para requests; construir la cadena una vez por lifecycle de mediator, invocar/enumerar con token de consumidor efectivo, respetar enumeración lazy y disposición de enumerator. Si un behavior acorta stream, cancelar/terminar upstream y liberar recursos. Documentar diferencia entre fallo de un elemento Result y excepción de enumeración. No introducir buffering por defecto ni reintentos automáticos de stream.

**Aceptación:** orden y modificación de elementos, primera lectura lazy, early break/dispose, cancelación antes y durante MoveNextAsync, excepción original, stream vacío, faltante/duplicado con diagnósticos; inclusión modular, AOT y ausencia de boxing evitable en escenarios medidos.

<a id="evo-204"></a>
### EVO-204 — Estrategias explícitas de publicación de notificaciones (P2)

**Paquetes:** Mediator y Mediator.SourceGenerators. **Depende:** 201–203. **Situación:** publicación secuencial/determinista ya existente. **Alcance:** seguir con ese default; permitir estrategia opt-in de publicación (por ejemplo sequential-stop, sequential-collect y parallel-bounded). Definir resultado de publicación separado si se requieren errores de múltiples handlers; no cambiar el retorno actual de Publish ni reinterpretar excepciones como errores de negocio.

**Implementación:** emitir lista/delegates de handlers tipados con índice estable; separar política de scheduling del dispatcher. Para parallel-bounded iniciar como máximo N, no resolver scopes de forma implícita: prohibir o documentar concurrencia de dependencias scoped no thread-safe y ofrecer estrategia secuencial por defecto. Capturar y observar todas las tareas iniciadas; ante cancelación no programar más trabajo, esperar/observar lo iniciado y propagar OCE del llamador. Agregar excepciones por orden de registro si se elige política collect; no perderlas. No añadir broker, persistencia ni garantía exactly-once.

**Aceptación:** cero handlers, orden heredado, fallo en primer handler y parada, collect con dos fallos, paralelismo ≤ N, cancelación antes y durante, ningún task sin observar, lifetimes reales, comportamiento ante excepción determinista. Benchmark de fan-out con distintos tamaños y comparación con implementación secuencial.

---

## Fase 3 — Validación: contratos más expresivos y coherentes

<a id="evo-301"></a>
### EVO-301 — Incidencias enriquecidas y validación parcial (P1)

**Paquete:** Validation (los consumidores de ValidationErrors se revisan juntos). **Situación:** errores de validación con field, message y code; no imponer semántica nueva al resultado. **Alcance:** propuesta de metadatos estructurados opt-in: severity, contexto de campos y agrupación/consulta; selección de propiedades para DataAnnotations donde sea posible. Mantener el contrato de `ValidationErrors` actual: failure sigue representando fallo; advertencias no deben convertir un éxito en failure ni desaparecer. Si se necesitan advertencias en éxito, usar un informe separado/new return type opt-in, no cambiar Result ni ValidationErrors por defecto.

**Implementación:** diseñar nuevo tipo o constructor/sobrecarga aditiva; no cambiar igualdad/serialización implícitas sin especificar. Métodos de consulta por path exacto y prefijo con delimitadores definidos, preserve ordering y duplicates; filtros de regla/propiedad deterministas, validar nombres desconocidos. DataAnnotations debe seguir su semántica; distinguir validación de propiedad vs validación de objeto cruzada y documentar exclusiones.

**Aceptación:** error/advertencia separados, agrupación por propiedad anidada, códigos repetidos, vacío, nulabilidad, serialización y API retrospectiva; comprobación de ProblemDetails/Contracts/Testing/FluentValidation que usan ValidationErrors sin pérdida de campos originales. Test de validación selectiva con regla cruzada explícita. Si no se justifica un nuevo tipo de informe, implementar solo consultas de agrupación.

<a id="evo-302"></a>
### EVO-302 — Contexto de validación, reglas selectivas y dependencias (P1)

**Paquetes:** Contracts y Validation. **Depende:** EVO-301. **Situación:** validadores fluidos ofrecen condiciones, cascadas, rule sets, child rules, async, message provider. **Alcance:** un contexto tipado por ejecución (datos del consumidor, cultura explícita, selección de RuleSet/propiedad) accesible desde reglas opt-in; ampliar selección parcial y reglas dependientes sin duplicar existentes. Evitar almacenar contexto por llamada en el singleton del validator.

**Implementación:** crear contexto inmutable/per-call y sobrecargas/new interfaces compatibles; mantener Validate/ValidateAsync existentes. Respectar selección por path anidado, dependencias entre reglas, orden estable, cascada y modificación de mensajes; decidir si dependencia ignorada por selección se ejecuta automáticamente o se reporta (recomendado: ejecutar prerequisito explícito o diagnóstico antes de validar). Evitar DI service locator y valores globales mutables. Async: verificar token antes/después de cada límite, no ejecutar rule dependiente con prerequisito fallido y propagar OCE. Códigos estables independientemente de cultura.

**Aceptación:** dos ejecuciones concurrentes con contextos diferentes en el mismo objeto; rule sets existentes intactos; selección por path anidado y colección; ciclos/ausencias de dependencias detectados al configurar; cascada/orden, cultura y código; regla async que ignora token y cancelación observada por wrapper. Medir baseline fluent sin contexto y variante contextual.

<a id="evo-303"></a>
### EVO-303 — Generadores de contratos genéricos, anidados y DI compuesta (P1)

**Paquetes:** Contracts.SourceGenerators y Contracts. **Depende:** 302. **Situación:** diagnóstico documentado excluye contratos genéricos/anidados; composición automática anidada existe pero no admite reglas inyectadas en hijos. **Alcance:** soportar estructuras concretamente delimitadas (primero genéricos top-level, luego tipos anidados accesibles, luego inyección en composición); mantener diagnósticos para formas no soportadas, sin devolver compilación inválida.

**Implementación:** añadir modelo de parámetros/restricciones, metadata identity de contenedores y nombres de validators; generar acceso a tipos donde las restricciones y accesibilidad lo permiten. No reabrir tipos no parciales a escondidas; seleccionar estrategia según ubicación del validator y diagnosticar imposibilidad. Resolver atributos heredados y propiedades ocultas con semántica vigente. Para DI compuesta, propagar constructores/registración de hijos, deduplicar dependencias por identidad y detectar ciclos de grafo; no generar singleton cuando una dependencia requiera otro lifetime. Generar las mismas reglas contextuales, async y selección de 302 donde la configuración declarativa pueda expresarse; limitar el MVP y documentar features no representables.

**Aceptación:** un generic con dos instanciaciones, constraints válidos/inválidos, clase anidada, colisión de aridad/hint, herencia; hijo con reglas DI y colecciones, ciclo detectado, lifetime scoped no capturado por singleton; errores con paths exactos, async/cancelación, código incremental determinista, compiler consumer aislado y AOT. Si una forma no se admite, diagnóstico RESULTCONTRACT explícito sin emisión corrupta.

<a id="evo-304"></a>
### EVO-304 — Composición de varios validadores por solicitud (P1)

**Paquete:** Contracts.Mediator. **Depende:** 301–303. **Situación:** un validador registrado y un mapper de error por request/response; requests sin validador pasan; orden -1000. **Alcance:** registro explícito de múltiples validators/selector de regla; estrategia stop-first o collect opt-in y orden estable. Un registro simple sigue validando una vez.

**Implementación:** resolver colección tipada con orden explícito o registro estable; adapter que ejecuta sync/async y acumula ValidationErrors sin perder code/path/duplicados; un único failure mapper por par de request/response. Evitar validación paralela por defecto (servicios scoped); seleccionar contexto y rule set por request mediante proveedor opt-in; rechazar combinación inválida en registro/construcción. No llamar next después de un error, cancelar entre validators; conservar bypass si no hay ninguno. Mapear advertencias en éxito solo si EVO-301 define informe separado y el consumidor lo pide.

**Aceptación:** 0/1/N validators, orden, stop-first, collect de dos failures, validadores sync+async, cancelación y ausencia de mapper, handler no invocado en fallo; mapper personalizado y generación DI sin reflexión. Test en composition root y aislamiento entre requests.

<a id="evo-305"></a>
### EVO-305 — FluentValidation: selección y metadatos sin duplicar motor (P2)

**Paquete:** Validation.FluentValidation. **Depende:** 301/302. **Situación:** ValidateAll sync/async/ValueTask ya existe y preserva códigos, mensajes y orden. **Alcance:** sobrecargas que acepten opciones/contexto de FluentValidation (RuleSets, propiedades y datos por llamada), preservar severity y custom state solo con proyección controlada; no materializar objetos arbitrarios sensibles en errores.

**Implementación:** construir/usar ValidationContext<T> por ejecución, aplicar opciones mediante mecanismos de la versión referenciada, reutilizar la conversión existente y el loop ValidateAll. Si se mapean warnings, ofrecer informe explícito de 301 y mantener el default anterior. No depender de Contracts; dejar lógica de reglas a FluentValidation y no adoptar una API externa no soportada por la versión real. AOT de este adaptador se declarará únicamente según capacidades demostradas de la dependencia.

**Aceptación:** distintos RuleSets, propiedades elegidas, datos contextuales, códigos/severidad e incidencias repetidas; ValidateAll conserva orden y cancelación, casos sync y async; opciones omitidas idénticas a comportamiento existente. Documentar compatibilidad de versiones, test de consumidor empaquetado.

---

## Fase 4 — Collections y Workflow: operaciones masivas y procesos funcionales

<a id="evo-401"></a>
### EVO-401 — Resultados por elemento y acumulación de errores (P1)

**Paquete:** Collections. **Situación:** Sequence/Traverse fail-fast, Partition y async streams materializantes ya existen; typed tier cubre menos operaciones. **Alcance:** API aditiva conceptual TraverseAll/TraverseAllAsync que devuelva un informe tipado con índice estable, valor/error por fila y recuentos, sin cambiar Traverse. Extender paridad tipada de Partition/FirstFailure/AllSucceeded donde el error tipado se conserve; no inventar un TError para vacío, usar Try/Option solo cuando dependencia existente lo permita (preferir Try).

**Implementación:** recorrido único, preservar orden, duplicados y posición original; distinguir estado vacío de todos fallidos. Sobrecargas IEnumerable/IReadOnlyList/array justificadas por costes; capacidad fiable desde interfaces conocidas, sin contar enumerando dos veces. Async materialización explícita; token revisado antes/después de await y disposición de enumerator. Fallo funcional de un elemento se acumula, excepción no se convierte salvo contrato explícito ya existente, cancelación aborta. Asegurar propiedad successes + failures = procesados y evitar buffers globales de vida ilimitada donde se prometa streaming.

**Aceptación:** 0 filas, todas correctas, todas fallo, mixtas con error tipado nullable, índices/orden/duplicados, inmutabilidad del informe, enumerador de una sola pasada, excepción/cancelación y disposal. Medir memoria para 100/1.000/100.000 elementos y comparativa con loop manual; delimitar allocations de informe materializado.

<a id="evo-402"></a>
### EVO-402 — Procesamiento asíncrono paralelo acotado (P1)

**Paquete:** Collections. **Depende:** 401. **Alcance:** TraverseParallelAsync opt-in, maxDegreeOfParallelism positivo, estrategia fail-fast o collect, y ordering explícito (orden entrada recomendado). No iniciar todas las tareas para luego meter semáforo; el límite debe acotar tareas y lectura anticipada real.

**Implementación:** usar mecanismo productor/consumidor de capacidad acotada o ventana de N tareas; asignar índice antes de programar, drenar y observar todas las iniciadas ante fallo/cancelación, liberar enumerator. Fail-fast: dejar de programar, señal interna a tareas cooperativas y observarlas; fijar si primer error significa primer completado o menor índice entre ya iniciadas según estrategia; no cambiar contrato de Traverse secuencial. Collect devuelve informe 401. No capturar SynchronizationContext en biblioteca. Documentar trabajo iniciado no revocable por token y ausencia de rollback.

**Aceptación:** con fake coordinado demostrar pico ≤ N, lectura bounded, orden con finalizaciones invertidas, fail-fast sin nuevos starts observables, múltiples fallos, exception/cancellation y ausencia de tareas huérfanas; async enumerable no materializado antes de tiempo. Benchmark throughput y allocation para N=1/4/16 con carga sync y async controlada. Sin Task.Run por elemento para I/O naturalmente async.

<a id="evo-403"></a>
### EVO-403 — Lotes y resultados incrementales (P2)

**Paquete:** Collections. **Depende:** 401/402. **Alcance:** BatchAsync sobre IAsyncEnumerable que produzca lotes acotados, y procesamiento por lotes que produzca informes parciales con offset/índice global. No convertir Collections en paquete generalista de operadores infinitos ni crear Streams nuevo.

**Implementación:** enumerar una vez, tamaño máximo positivo, producir último lote incompleto salvo opción explícita; no reutilizar buffer entregado mutable; no ocultar que un informe emitido es un resultado parcial. Token por enumeración y cada lote, early break libera origen; posibilidad de procesar cada lote secuencial o con límite 402. Documentar orden, fail-fast, repetición de enumeración y memoria O(batch + concurrencia).

**Aceptación:** tamaños 1/N/N+1, origen vacío/infinito acotado por Take y disposal, lote incompleto, cancelación durante lectura/proceso, offset estable y errores por fila. Prueba de importación ERP ficticia sin cargar todo el fichero en memoria; medir memoria máxima con dataset creciente.

<a id="evo-404"></a>
### EVO-404 — Fan-out/fan-in de ramas independientes en Workflow (P1)

**Paquete:** Workflow. **Situación:** pipeline secuencial y compensaciones, recovery y branch; fan-out fuera de alcance actual. **Decisión previa:** aprobar ampliación expresamente. No paralelizar los pasos actuales automáticamente.

**Alcance:** nodo paralelo opcional con estado común tratado como sólo lectura; cada rama devuelve un resultado/estado independiente; función explícita de merge ordenado, maxDegree positivo. MVP no admite mutación compartida ni recursos transaccionales no thread-safe; si TState mutable el contrato exige copias o inmutabilidad del consumidor.

**Implementación:** extender builder/nodes/runner con descriptor de rama y join; cada rama lleva su propia lista de compensaciones y su estado exitoso. Al fallar, detener programación y esperar/observar ramas iniciadas antes de compensar; registrar orden estructural (índice de rama y paso, determinista), compensar en inverso del orden definido y preservar errores primarios/compensación. En éxito, juntar estado mediante merge tipado único. Acordar si error se elige por registro o completitud; recomendado menor índice fallido observable y errores secundarios separados, sin reescribir resultados de workflows secuenciales. No prometer que compensar revierta side effects. Mantener límites de cancelación y política de compensación excepcional del paquete.

**Aceptación:** dos ramas independientes, mezcla de estados, merge invocado una vez solo en éxito, límite y orden determinista, fallos simultáneos, compensaciones de solo pasos exitosos, fallo de compensación, excepciones/cancelación durante ramas según política opt-in, pruebas de no fuga de tareas. Test de ausencia de carrera en estado interno del builder (reutilización concurrente de workflow inmutable).

<a id="evo-405"></a>
### EVO-405 — Composición de subworkflows, iteración y observación (P2)

**Paquete:** Workflow. **Depende:** 404 para combinar con ramas; subworkflow secuencial puede entregarse antes por PR independiente. **Alcance:** nodos reutilizables con mismo TState; iteración controlada por contador máximo/colección o condición explícita, progreso por observer opt-in con ID de paso y estado de ejecución (sin serializar TState). No scheduler, pausas persistentes, BPMN ni motor distribuido.

**Implementación:** definir subworkflow como plan de nodos integrado que participa en el mismo stack de compensaciones, o como nodo aislado cuya compensación está declarada; elegir una semántica única antes de implementar. Recomendado integrar nodos y evitar doble recovery dentro de subworkflow. Para loops, máximo explícito y token por vuelta; registrar cada paso exitoso antes de avanzar. Observer separado del estado, eventos Started/Completed/Failed/Compensated, contrato explícito de excepción del observer y sin publicaciones bloqueantes por defecto. No guardar datos completos ni secretos en eventos.

**Aceptación:** subworkflow reutilizado dos veces, fallos internos/externos con compensación exactamente una vez, loop 0/N/máximo excedido, cancelación, observador ausente/sano/que lanza conforme a política, paths de steps únicos y orden; validar inmutabilidad. Medir overhead de observer deshabilitado y comprobar AOT.

---

## Fase 5 — Resiliencia e infraestructura

Todas las tareas que agregan políticas requieren el uso real repetido nombrado por el propietario según AGENTS.md. La biblioteca ya dispone de retry, backoff exponencial, timeout por intento, circuit breaker, hedging, fixed-window rate limiter y telemetría; no volver a implementarlos como funcionalidades nuevas.

<a id="evo-501"></a>
### EVO-501 — Límite de concurrencia y bulkhead (P1, condicionado)

**Paquete:** Resilience. **Alcance:** política opt-in de concurrencia con maxConcurrency, queueLimit y límite de espera opcional; capacidad por instancia de política, no global. Bulkhead significa aislamiento entre pools/políticas, no un duplicado semántico de rate limiting. API conceptual `ConcurrencyLimit(maxConcurrency, queueLimit)` en el builder.

**Implementación:**
1. Diseñar adquisición FIFO, lease de liberación idempotente y fail-fast al llenar cola. Garantizar liberación en finally para fallo, excepción, cancelación y timeout. La cancelación de cola libera posición, no consume permiso.
2. Definir qué cuenta como unidad: cada intento físico incluido hedging/retries, no la operación lógica; dos políticas separadas aíslan pools. Si hay timeout y el intento ignora token, conservar el lease hasta que la tarea real termine; observar completitud aunque el caller ya haya retornado. Sin ello se podría superar el límite físico. No esperar indefinidamente en el caller; documentar agotamiento por operaciones no cooperativas.
3. Definir orden de composición con rate limiter y circuit breaker evitando reservar permisos durante backoff o mantener una plaza de circuit probe al esperar indefinidamente; modelar prueba de cancelación en cada adquisición. Default sin limitador no cambia ruta.
4. Si se rechaza por saturación, error con código estable específico, no mezclar con timeout ni rate-limited; typed result exige mapper explícito compatible y no fabricar TError. Documentar telemetry acotada.

**Aceptación:** ≤N invocaciones activas, FIFO/cola completa, varias policies aisladas, hedging concurrente con límite, cancelación en cola, fallo/throw, timeout no cooperativo mantiene lease hasta finalizar, rechazo tipado y no deadlocks. Fakes con TimeProvider y sin wall clock; mediciones de asignación y overhead con limitador deshabilitado y activo.

<a id="evo-502"></a>
### EVO-502 — Presupuesto temporal global y backoff configurable (P1, condicionado)

**Paquete:** Resilience. **Depende:** 501 cuando se combine con cola. **Situación:** timeout por intento, retry y clasificador transitorio ya existen. **Alcance:** presupuesto global opt-in que cubre espera de cola, rate limiter, retry/backoff, hedging y ejecución (incluyendo elapsed desde entrada); estrategia de delay configurable con límite, jitter inyectable y política por error. No reinterpretar Timeout existente.

**Implementación:** calcular deadline monotónico por operación desde TimeProvider, no DateTime.UtcNow; cada espera/intento toma min(presupuesto restante, límite local), no iniciar cuando se agota. Diferenciar cancelación del caller (OCE) de deadline global (error de timeout o código separado según contrato); preservar error de intento ya existente cuando no se agotó global; definir precedencia si ambos tokens se cancelan (caller siempre conserva control). Reutilizar cancelación segura y gestión de timers existente; observar operaciones no cooperativas sin bloquear el retorno. Delay strategy recibe intento/error/tiempo restante, validar negativo, infinito y overflow, clamp al maxDelay y al presupuesto; default reproduce backoff actual y no introduce random global no testeable.

**Aceptación:** presupuesto antes del primer intento, durante cola/backoff/hedging y después de un éxito tardío; no inicia tras deadline, caller cancela simultáneamente, retry clasificador no ejecutado después de presupuesto, delays extremos/estrategia que lanza propagada, TimeProvider artificial sin sleeps. Probar typed/null error, compatibilidad del builder anterior, límites de timers y benchmark controlado.

<a id="evo-503"></a>
### EVO-503 — Sliding-window y políticas de admisión avanzadas (P2, condicionado)

**Paquete:** Resilience. **Depende:** 501/502 para composición. **Alcance:** tipo de rate limit opt-in alternativo al fixed-window, comenzando con sliding-window segmentado con parámetros explícitos (window, segments, permits, queue). Token bucket solo si un caso de uso posterior lo requiere. No sustituir silenciosamente el algoritmo actual.

**Implementación:** usar tiempo monotónico, buckets/segmentos con contadores acotados, avanzar ventana al cruzar el límite, control de overflow y reglas al cambiar de segmento. Reutilizar contratos de cola FIFO/cancelación cuando tengan sentido sin abstraer prematuramente. Diferenciar permit de start vs lease de concurrencia. Exponer retry-after estimado solo si semántica y precisión quedan documentadas; no garantiza un próximo turno. Validar parámetros positivos, límites de timers y configuración incompatible. No introducir métricas con etiquetas sin límite.

**Aceptación:** límites en frontera y ventana móvil, fake clock que avanza múltiples segmentos, cola llena y cancelación, concurrencia multi-thread, tiempo no monotónico defensivo, composición con deadline y concurrency, comparación fixed-window anterior intacta. Medir overhead y memoria según segmentos/N.

<a id="evo-504"></a>
### EVO-504 — Configuración DI validada y recarga controlada (P2)

**Paquete:** Resilience.DependencyInjection. **Depende:** 501–503 para opciones nuevas. **Situación:** registro default/keyed/per-request desde fábrica, options y configuration; policies singleton con estado. **Alcance:** validar config al inicio opt-in, named config y recarga solo si no rompe estado compartido; API alternativa, no cambiar vida/captura de policies actuales.

**Implementación:** validar opciones conjuntamente antes de crear policy (rango/compatibilidad/cola/delay); exponer errores claros por nombre pero no secretos. Para reload, diseñar un accessor opt-in que entrega snapshot de policy por operación y realiza swap atómico solo de nueva configuración válida; operaciones en vuelo conservan policy anterior y su estado. Circuit/limiter nuevos inician estado según decisión explícita (recomendado: reset documentado; nunca transferir permisos/tareas). Si no es posible aceptar reset, posponer reload y ofrecer config a inicio. Acotar políticas viejas, Dispose suscripciones/timers cuando corresponda; conservar última config válida al recibir inválida y reportar de forma acotada. Preservar keyed TryAdd; ruta IConfiguration documenta trimming/reflection actual, opción tipada AOT por separado.

**Aceptación:** singleton/key/nombre/por tipo existentes, opciones inválidas startup y reload, dos consumidores aislados, swap concurrente y operaciones en curso, estado reset explícito, lifecycle IDisposable y fugas de subscriptions; configuraciones repetidas; sample AOT con opciones tipadas.

<a id="evo-505"></a>
### EVO-505 — HTTP streaming, descargas y límites de cuerpo (P1)

**Paquete:** HttpClient. **Situación:** envío raw transfiere ownership de HttpResponseMessage, lectura typed materializa, presupuesto de ProblemDetails ya existe. **Alcance:** streaming de éxito y límites de cuerpo configurables; transferir a Stream destino del consumidor o devolver wrapper propietario explícito; no convertir la ruta raw en fuga de recursos. Upload streaming solo si caso real y contrato de HttpContent ownership claro; no añadir retry al adaptador.

**Implementación:** usar ResponseHeadersRead en la ruta explícita; verificar status antes de procesar body, consumir stream progresivamente con límites de bytes tanto con Content-Length como sin él; el límite se aplica a bytes realmente leídos (documentar si descomprimidos). Un contador evita overflow y lee a lo sumo lo necesario para detectar exceso. Mantener clasificación actual de HTTP/transport/timeout; introducir failure kind/código opt-in para tamaño excedido si se justifica, con SemVer revisada y mapeo de ProblemDetails intacto. Dispose response/stream en todos los caminos cuando sea suyo; si se transfiere wrapper, documentar quién dispone, exactamente una vez. No disponer Stream del consumidor que se pasó como destino y declarar riesgo de escritura parcial, sin prometer atomicidad. Para JSON en stream usar JsonTypeInfo<T> en rutas AOT; no depender de opciones reflection por defecto.

**Aceptación:** fake HttpMessageHandler con stream que cuenta lecturas/Dispose, éxito binario, Content-Length correcto/mentiroso/ausente, exactamente límite y límite+1, 4xx/5xx con ProblemDetails, stream que falla a media lectura, cancelación antes/tras headers, timeout real vs cancelación caller, destino parcialmente escrito. Test de que ejecuta un solo send. Medir working set/asignación con contenido grande sin cargar todo. Documentar backpressure, ownership y ausencia de retries.

<a id="evo-506"></a>
### EVO-506 — Integración ASP.NET Core: OpenAPI, políticas y paginación (P1)

**Paquete:** AspNetCore. **Situación:** conversión MVC/minimal, typed results, success shapes y ProblemDetails con política de detalle ya presentes. **Alcance en subPRs:**
- Produces metadata opt-in para endpoints y helpers: documentar status/error schema consistentes con resultado (incluido validación); no inferir por reflection todos los posibles códigos de negocio.
- Un registro de política global/por endpoint de mapping de ErrorType/código, detalle e internacionalización (con servicio traductor explícito). Default permanece actual; selector por llamada prevalece, política endpoint después, global después y default último. Código de error y status no cambian con cultura; no exponer detalles de errores internos por omisión.
- Result paginado: contrato aditivo, preferir wrapper DTO genérico que preserve items, size, total cuando conocido y cursor explícito alternativo; validar size/page positivos y no mezclar cursor/offset. No introducir consultas, ORM ni ejecutar Count() implícito.

**Implementación:** añadir helpers de endpoint metadata y formato RFC 9457 mediante mecanismos ASP.NET Core soportados; mantener MVC/minimal behavior, typed result metadata y contratos de validación. Integración de traducción mediante delegate/DI opt-in, contexto por request, fallback de localización documentado. Paginación solo empaqueta datos que consumidor ya tiene; conservar JsonTypeInfo/Native AOT cuando corresponda y no obligar a instalar generador OpenAPI innecesario.

**Aceptación:** integración WebApplication/TestServer con endpoints success/validation/error/204/201/202, OpenAPI producido coherente cuando se configura, precedencia exacta de selectors, redacción de servidor, dos culturas y códigos estables; página vacía/total desconocido/cursor; JSON AOT, MVC y minimal sin cambios default. No afirmar metadata exhaustiva si el consumidor configura códigos dinámicos.

---

## Fase 6 — Foundation: estabilidad, composición y compatibilidad

<a id="evo-601"></a>
### EVO-601 — Core: estabilidad y optimización guiada por medidas (P3)

**Paquete:** ResulTus. **Alcance:** no añadir APIs por simetría estética. Revisar casos reales que requieran interoperabilidad entre tier unit/value/typed; si se pueden resolver en Extensions, hacerlo allí (EVO-602). No añadir propiedad Value, no alterar record struct, igualdad, tamaños, layout ni default de Result/Error sin decisión arquitectónica excepcional y revisión de consumidores.

**Implementación:** inventariar contratos de acceso a valores/errors y casos de null, default y typed null; comparar con los escenarios públicos que motivan la propuesta. Construir pruebas de invariantes y benchmarks afectados sobre success/failure, struct vs reference payload, rama de Match/TryGet, allocs. Evaluar inlining/copia y cualquier coste en TFM. Si no se encuentra beneficio reproducible, cerrar sin cambio funcional. No optimizar mediante boxing, cachés globales de mensajes ni suprimir guards de contrato.

**Aceptación:** snapshot pública sin cambios salvo aprobación de API aditiva demostrada, tests de invariantes existentes y nuevos, 0 B en filas no materializantes de ambos caminos, medidas reproducibles sin regresión relevante según Performance Charter. Mantener empaquetado y consumidores antiguos.

<a id="evo-602"></a>
### EVO-602 — Composición multiresultado y sintaxis LINQ (P2)

**Paquete:** Extensions. **Alcance:** completar combinadores para typed tier cuando falten (no volver a introducir Map/Bind/Ensure/Recover existentes), como Zip/Combine de dos resultados con error común y selector; elegir nombres/sobrecargas con pruebas de ambigüedad. Añadir Select/SelectMany compatibles con query syntax, opt-in por namespace existente, sin duplicar comportamiento de Map/Bind; condicionales solo con caso concreto que no cubra Ensure/Recover.

**Implementación:** core de combinador invoca selector una vez si ambos success; default primer error por orden de argumentos, no acumula salvo API nombrada y tipo de error explícito; no construir TError artificial. Para SelectMany de tres parámetros conservar proyección y cortocircuito. Async Task/ValueTask únicamente si tiene uso claro, await una vez, no convertir OCE, preservar excepciones. Evaluar conflictos con LINQ de IEnumerable y resolución C# de Result<T> vs typed/Unit. Reutilizar extensiones existentes en lugar de duplicar lógica.

**Aceptación:** tabla 2×2 de success/failure, selector no llamado en failure, typed error null conservado, orden de primer error, projection once, LINQ query compila con 2/3 from y failure, overloads existentes y nuevos no ambiguos; async cancelación. Medición sync: sin asignación extra de combinador no materializante respecto al equivalente manual; closures de LINQ se miden y documentan.

<a id="evo-603"></a>
### EVO-603 — Deserialización estricta de Error/Union opt-in (P2)

**Paquetes:** Serialization y Union. **Situación:** envelope de Result ya estricto; Error y lectores Union conservan last-valid para ciertos duplicados por compatibilidad. **Alcance:** opciones aditivas de lectura estricta para miembros reconocidos, duplicados/contradicciones y formas externas. Mantener wire de escritura y lectura compatible por defecto. No imponer unicidad recursiva de payload arbitrario (su converter tiene contrato propio).

**Implementación:** extender opciones de registro de converters o nuevos converters específicos, no un switch global mutable; estado por documento/branch usando flags acotados, validar discriminante y payload obligatorio/ausente según contrato, errores JsonException claros sin exponer payload. Diferenciar política de miembro desconocido (ignorar/rechazar explícito) y duplicados solo de miembros reconocidos; legacy sigue last-valid. Conservar null/None semantics y serializers de payload con JsonTypeInfo en AOT. Si cambian APIs de registro de opciones, test de composición Result+Union y no duplicar converters.

**Aceptación:** corpus golden bytes de la versión actual, strict rechaza duplicado de Code/discriminante/payload reconocido, ramas contradictorias, discriminante sin valor/inválido; legacy conserva resultados previos, ningún cambio en serialización, payload custom conserva reglas, null/escaped/orden variable. Tests SourceGen JSON y AOT/trimming; benchmark del path legacy y strict sin leer dos veces el body.

<a id="evo-604"></a>
### EVO-604 — Operadores de Option, Either y Union (P2)

**Paquete:** Union. **Alcance:** inventariar operadores existentes antes de crear nuevos; completar operaciones faltantes con casos de uso (por ejemplo Zip/Combine Option, MapLeft/MapRight/BiMap Either, filtrado o recuperación de None, Match/Map de ramas sin pérdida de tipo). Añadir transformación entre Result y Option/Either únicamente en extensiones de interoperabilidad y no perder significado de fallo: exigir función para generar error desde None o política explícita para descartar error.

**Implementación:** preservar discriminante, igualdad y valor default según contrato, mantener tipos genéricos sin boxing y guard clauses; no invocar selector en rama no activa. Componer usando implementación existente de Match cuando no añada coste innecesario. Usar nombres que no sean ambiguos cuando ambos tipos son iguales, no depender de implicit conversion ambigua. Si se propone LINQ sobre Option, evaluar junto a 602.

**Aceptación:** leyes identidad/composición/short-circuit comprobadas con matrices de ejemplos, None y default, Some(null) según contrato, Either left/right y mismos tipos, errores no descartados implícitamente, selectores no invocados, API compile checks y benchmark de valor/ref payload.

<a id="evo-605"></a>
### EVO-605 — Uniones generadas genéricas y anidadas (P2)

**Paquetes:** Union.SourceGenerators y Union. **Depende:** 604 para nuevos operadores. **Situación:** se documentan límites top-level/no-genérico y reglas de variantes. **Alcance:** primero `partial record MyUnion<T>` con variantes dependientes de T, luego tipos anidados compatibles con accesibilidad; Match exhaustivo y TryGet por variante. No permitir variantes ref-like ni constructores que no puedan emitirse con seguridad hasta definir contrato.

**Implementación:** ampliar UnionExtraction/UnionModel para cadena de contenedores, metadata name arity/restricciones, parámetros de variante, accesibilidad y nombres cualificados. Emitir declaración parcial coherente, no reproducir atributos no repetibles. Distinguir variantes homónimas de distintas aridades y hints; validar colisiones de métodos/property antes de AddSource. Preservar semántica de igualdad, default y discriminante actuales; cualquier ampliación de operador que afecte wire requiere spec/version propia. Mantener diagnósticos existentes y crear IDs nuevos sin reutilizarlos para otros significados.

**Aceptación:** tipo genérico closed/open en consumidor, restricciones, dos tipos misma aridad/nombre en namespace diferente, contenedor anidado y variantes escaped, Match con rama ausente no compila, equality/hash y JSON en rutas soportadas, errores por formas imposibles; incremental test sin reemisión de tipo no afectado, AOT/consumer empaquetado.

<a id="evo-606"></a>
### EVO-606 — Interoperabilidad con uniones nativas de C# (P3, exploración)

**Paquetes:** Union y Union.SourceGenerators. **Depende:** 604/605 si comparte abstracciones. **Alcance:** estudiar la capacidad real de la versión oficial del SDK y lenguaje en la matriz; el README actual documenta uniones nativas net11.0, pero verificar sintaxis/contratos con el compilador realmente soportado antes de publicar APIs. En TFM/SDK sin capacidad, ningún tipo incompatible debe filtrarse al metadata público.

**Implementación:** primero spike de compilación/consumidor con conversiones explícitas y Match, sin añadir dependencia al Core. Si hay ruta portable mediante código generado condicionado, aislarla por capacidad del compilador, no por inferencia de TFM únicamente; diagnósticos cuando el consumidor intenta opción no soportada. Comparar resultado/error/None y ambigüedad de tipos iguales. No convertir silenciosamente unions de biblioteca en nativas ni prometer compatibilidad wire automática. Si no aporta valor a consumidores o no es estable en todos los targets previstos, documentar resultado y cerrar el spike.

**Aceptación:** matriz de compiladores reales (positivos y negativos), información precisa de soporte, equivalencia de casos y ausencia de cambios en consumidores .NET 8–10; prueba AOT de ruta elegida. No se asignará release hasta validar el spike.

---

## Fase 7 — Experiencia de desarrollo, observabilidad y pruebas

<a id="evo-701"></a>
### EVO-701 — Analyzers: análisis de flujo y detección de outcomes ignorados (P1)

**Paquete:** Analyzers. **Situación:** RESULT001–009 ya detectan diversas formas sintácticas de ignorar resultados, reads sin guard y error inline. **Alcance:** mejorar precisión con análisis semántico de flujo; detectar asignación local que nunca se consulta o se sobrescribe y accesos que no están protegidos en su rama efectiva. No tratar cada asignación/return/pasada a método como pérdida, y respetar descartes explícitos si el contrato actual los admite.

**Implementación:** usar IOperation/ControlFlowGraph y semantic model, limitar dataflow al miembro local, modelar alias/assignment/return/escapes conservadoramente; diagnóstico solo cuando se demuestre que resultado no se observa o acceso inseguro es alcanzable. Considerar short-circuit booleano, early return, pattern matching, TryGet/Match, closures y await; no inferir que un método arbitrario consume o no un resultado si no se puede demostrar. No cargar assemblies del consumidor ni ejecutar su código. Mantener diagnostic IDs y severidad de casos existentes; nuevos casos que no eran previamente reportados deben tener ID/opt-in adecuado y no cambiar reglas sin documentar. Añadir comprobaciones de boxing únicamente si la conversión semántica se observa y hay alternativa válida, no por heurística textual.

**Aceptación:** suite de positivos/negativos por rama, alias local, sobrescritura, return, paso a método, discard, async Task/ValueTask y cancellation; no falsos positivos en muestras existentes ni código generado; benchmark de tiempo/allocs del analyzer con proyecto grande y cancelación de análisis; matriz de compiladores soportados y editorconfig. Si un análisis interprocedural es necesario, dejarlo como otro spike, no bloquear primer incremento.

<a id="evo-702"></a>
### EVO-702 — Code Fixes seguros (P1)

**Paquete:** Analyzers. **Depende:** 701 para reglas nuevas; fixes para reglas existentes pueden entregarse antes. **Alcance:** code fixes para transformaciones mecánicas probadas (empezar por RESULT004: Bind puro que envuelve Success → Map), luego otros diagnósticos con reparación segura. No ofrecer automáticamente discard, Success ficticio ni swallow de errores como solución de un outcome ignorado.

**Implementación:** añadir CodeFixProvider con APIs Roslyn Workspace compatibles con el host real; comprobar formato de distribución de analyzer/code fix y que sus assemblies/dependencias no entren en runtime del consumidor ni rompan CLI. Exponer fixes solo si los símbolos/overloads de forma corregida se resuelven al miembro previsto y preservan evaluación, nullability y tipo de retorno. Preservation trivia, imports solo necesarios, elastic formatting, soportar FixAll únicamente si es seguro al aplicarlo repetidamente. Si no puede determinar la intención, ofrecer diagnóstico sin fix. No cambiar el SDK mínimo sin aprobación.

**Aceptación:** verificar transformación fuente exacta y compilación antes/después, mismo resultado y efectos en casos mecánicos, negativos sin fix, FixAll idempotente, código con aliases/imports y diferentes niveles de lenguaje; prueba de consumo empaquetado CLI/host de IDE soportado mediante tooling apropiado. No anunciar integración para IDE que no se haya probado.

<a id="evo-703"></a>
### EVO-703 — Catálogo de errores tipado y localización opt-in (P2)

**Paquetes:** SourceGenerators (Core solo si el contrato mínimo de atributos requiere ampliación; revisión EVO-601). **Situación:** fábricas [ResultErrors]/[ErrorFactory], códigos constantes y diagnósticos ya existentes. **Alcance:** catálogo inmutable de metadata (code, ErrorType, template/identificador de recurso opcional, parámetros); generación sin instanciar errores, búsqueda por code según alcance explícito. Localización a través de proveedor del consumidor, no mediante ResourceManager/DI obligatorio en Core ni cambio de mensajes por defecto.

**Implementación:** extraer modelo de fábrica validado con código/categoría/param metadata; definir alcance por tipo o catálogo explícito (no asumir que code es globalmente único); detectar duplicados según scope y emitir metadata determinista ordenada por ordinal, con acceso sin reflexión. Si se ofrece traducción en fábrica, crear ruta/overload explícito que recibe cultura y proveedor de plantillas; preservar código/tipo, placeholders permitidos y formato de parámetros; validar recurso/plantilla con fallback documentado si falta traducción, no ocultar error de configuración. No almacenar mensajes de instancia ni parámetros reales en catálogo. Los atributos del Core actuales deben seguir funcionando con la versión anterior donde sea compatible.

**Aceptación:** catálogo de varias fábricas, overloads con mismo code, genéricos/anidados, códigos y templates escapados, lookup inexistente, duplicado/conflicto, cultura 1/2 y fallback, factory original sin cambios, estabilidad de hints y metadata; no reflexión en AOT, pruebas incrementales. Si servidor consume metadata para docs, comprobar no se exponen detalles sensibles por defecto.

<a id="evo-704"></a>
### EVO-704 — Logging estructurado configurable y redacción (P2)

**Paquete:** Logging. **Situación:** extensiones ILogger sync/async/typed/ValueTask y supresión de mensajes ya existen. **Alcance:** configuración opt-in de niveles por categoría/error outcome, propiedades contextuales explícitas (correlation ID, dimensión acotada), redacción selectiva. Preservar campos, event IDs y niveles default existentes. No registrar DTO completos, contraseñas, tokens, PII ni Error.Message por defecto adicional.

**Implementación:** diseñar options/delegate de política inmutable, evaluar IsEnabled antes de generar estado/delegate de enriquecimiento, respetar supresión de mensajes como regla máxima; no generar JSON/ToString de typed error salvo describer explícito y permitido. Si se añade contexto, proyectar pares conocidos con reglas de colisión (campos reservados no se sobrescriben), clave/valor tipados y sin cache global de datos del caller. Correlación desde parámetro/Activity.Current si se solicita; no crear span propio y no disponer scopes ajenos. No introducir dependencia obligatoria de Diagnostics.

**Aceptación:** fake ILogger comprueba nivel/eventId/structured state, enabled vs disabled, redacción de mensaje/secreto incluidas excepciones conforme a contrato, colisión de campo reservado, correlation ausente/presente, tipos de error typed y null, async/cancelación. Mantener resultado original intacto. Benchmark de logging deshabilitado y enabled en success/failure con y sin opciones; evitar trabajo si no hay listener.

<a id="evo-705"></a>
### EVO-705 — Correlación y telemetría contextual de operaciones (P2)

**Paquetes:** Diagnostics y, si un módulo ya posee telemetría propia, integración opt-in de ese módulo. **Situación:** Activity/DiagnosticListener, métricas con tags acotados, suppression ya existentes. **Alcance:** opciones de tags/contexto de operación y correlación con Activity padre; enriquecer medidas de operaciones reales de Collections/Workflow/Resilience/Mediator desde sus hooks sin convertir Diagnostics en dependencia obligatoria ni exportador OpenTelemetry.

**Implementación:** definir nombre estable e instrumentos nuevos solo con métrica y unidad documentadas; usar ActivitySource existente, respetar trace parent y sampling; no crear spans sin listener por default. Métricas mantienen dimensión acotada (outcome, error type, estrategia/step category controlada), jamás code libre, correlation ID, tenant ID, nombre de usuario o texto de error como etiqueta métrica. Los detalles de instancia solo se incorporan a spans/logs bajo política explícita y redactada. Medir TimeProvider/Stopwatch apropiado sin doble medición ni alterar el resultado. Si se exponen callbacks de métricas, definir política de excepción sin afectar control flow accidental.

**Aceptación:** ActivityListener/MeterListener controlados, span padre/hijo y status, time y units correctos, success/failure/exception/cancelación y eventos válidos, sin listeners sin trabajo innecesario, cardinalidad acotada bajo miles de códigos, no secretos en tags, ejecución concurrente sin mezclar contextos. Benchmarks comparables de listener ausente/presente y pruebas AOT de integración.

<a id="evo-706"></a>
### EVO-706 — Assertions expresivas y framework-agnostic (P2)

**Paquete:** Testing. **Depende:** 301 para datos ampliados. **Situación:** ShouldSucceed/ShouldFail, variantes Task/ValueTask y asserts de contratos ya existen; comprobar qué asserts específicos están presentes antes de crear otros. **Alcance:** código/tipo de Error, predicate de error tipado, validación por path/code/severity cuando disponible, colección de resultados con fallo de índice, chaining sencillo que conserve el tipo y extensiones async donde tengan uso.

**Implementación:** reutilizar ResultAssertions/ContractValidationAssertions y ResultAssertionException. Ejemplos conceptuales ShouldFailWithCode, ShouldFailWithType, ShouldContainValidationError (si no existen ya), ShouldAllSucceed. La comparación usa Error como valor, StringComparison.Ordinal para code, equality comparer configurable para typed error; sin dependencia de xUnit/FluentAssertions. Async await exactamente una vez, preservar cancelación/excepciones originales; no bloquear con .Result. Mensajes claros con esperado/actual e índice/path, no volcar objetos de éxito ni información sensible no solicitada. Para secuencias, enumerar una vez y documentar stop-first o collect; no enumerar flujos sin límite.

**Aceptación:** tres tiers, typed null, discrepancia code/type/path/duplicados, error de tipo esperado pero código distinto, colección vacía/mixta/una sola pasada, async success/failure/cancelación/fault, mensajes consistentes y sin secretos. Pruebas que demuestran el assert falla cuando el producto es incorrecto, no solamente positivos. Mantener assertions previas y su retorno.

<a id="evo-707"></a>
### EVO-707 — Infraestructura técnica compartida entre generadores (P3, condicionado)

**Paquetes afectados:** SourceGenerators, Mapper.SourceGenerators, Contracts.SourceGenerators, Mediator.SourceGenerators y Union.SourceGenerators; no paquete NuGet adicional. **Alcance:** spike de duplicación demostrada (renderizado de tipos/contenedores, hints, identificadores, literal escaping y diagnósticos de forma). Extraer solo utilidades realmente idénticas y estables; no introducir framework de generación ni unificar lógica de negocio.

**Implementación:** comenzar con inventario de implementaciones, diferencias semánticas y duplicación de tests. Seleccionar una utilidad pura (ej. nombre de contenedor con aridad), añadir pruebas de bordes y migrar un generador pequeño. Preferir código fuente compartido/compilado en cada assembly si se evita dependency loading en host Roslyn; no añadir dependencia de runtime ni package transitive de generadores. Migrar un generador por PR, comparar contenido/hints/diagnósticos y performance incremental antes/después. Si la utilidad semánticamente difiere, dejar implementaciones locales separadas. Evitar abstracción que obligue a versionar todos los paquetes conjuntamente.

**Aceptación:** equivalencia byte a byte del código generado para fixtures previas excepto cambios explícitos, hints y diagnostics estables, dos compiladores compatibles, test de pack/restore/consumer por generador (incluyendo instalar varios juntos), medición incremental. Sin producto nuevo ni publicación obligatoria simultánea. Si el spike no reduce complejidad real, registrar descartado y no tocar generadores.

---

## 6. Ejercicios de consumidor y milestones de funcionalidad

Estos escenarios se crean de forma incremental como pruebas de integración/consumidores aislados del código de negocio real, idealmente en el harness empaquetado y en samples cuando un ejemplo sea mantenible. No se modifica Arquitectura por defecto; cada integración externa exige su propia autorización. No introducir dependencia de ORM ni de infraestructura de producción en ResulTus.

| Escenario | Qué debe ejercitar | Salida observable |
|---|---|---|
| M1 — Alta y actualización de cliente | EVO-101, 102, 103, 302 | DTO proyectado sin miembro confidencial; actualizar instancia existente sin modificar Id ni campos omitidos; validación en fallo no muta entidad. |
| M2 — Slice de solicitud de pedido | EVO-201–204, 301–305 | Root selecciona módulo de ventas; validator detiene petición inválida, handler válido corre una vez, notificaciones según política explícita y stream cancelable. |
| M3 — Importación masiva | EVO-401–403, 501 | Procesar un origen incremental con 100.000 filas sintéticas sin cargar todo de una vez; concurrencia real acotada; índice/errores por fila; ningún trabajo nuevo tras cancelación observada; memoria medida, sin fijar cifra inventada. |
| M4 — Proceso de pedido | EVO-404/405, 502 | Validaciones independientes, join determinista, pasos exitosos compensados una sola vez cuando falla otra rama; presupuesto global y cancelación probados. |
| M5 — Interoperabilidad HTTP | EVO-505/506, 603, 704/705 | Descargar stream acotado y cerrar correctamente; mapping de ProblemDetails y OpenAPI verificables, datos sensibles ausentes en observabilidad; JSON legacy y estricto controlados. |
| M6 — Utilidad de desarrollo | EVO-601–606, 701–703, 706/707 | Expresividad adicional sin cambiar contratos Core, C# generado compila, diagnósticos sin falsos positivos conocidos, fix seguro, asserts que detectan regresión; consumidor empaquetado y AOT donde se prometa. |

## 7. Seguimiento y forma de iniciar un EVO

No se abrirán todas las issues de golpe. Mantener un backlog priorizado, iniciar un EVO o pequeño grupo independiente en cada ciclo, conservar la trazabilidad y no declarar fechas de entrega sin estimación. Una issue puede dividir un EVO en subissues conservando identificador padre (p.ej. EVO-506a/b/c); al cerrar comprobar todas las aceptaciones. Para mantener foco, no comenzar la siguiente fase de un paquete si la API anterior aún no está integrada y publicada cuando sea necesario.

### 7.1 Plantilla de issue de implementación (reutilizable)

- **Título:** `[EVO-xxx] <resultado observable>`
- **Referencia:** enlace a esta ficha y commit de main desde el que se implementa.
- **Motivación:** consumidor real, problema reproducible y solución manual actual.
- **Alcance:** paquetes/archivos permitidos; API y comportamiento propuestos; casos excluidos.
- **Decisiones pendientes:** alternativas, compatibilidad, ownership, cancelación, concurrencia, dependencias; responsable de aprobar cada una.
- **Pruebas de aceptación:** Given/When/Then (lista verificable), incluyendo compatibilidad/AOT/benchmark si corresponden.
- **Plan de implementación:** ODD S#, pasos de tests → implementación → docs → snapshot → validación; una PR por unidad.
- **Release:** propuesta SemVer por paquete, versión/baseline confirmadas, pruebas de consumidor y gates.
- **Cierre:** issue/PR/commit, CI y release verificada; cambios de alcance explicados.

### 7.2 Primer sprint propuesto (no implica inicio de implementación)

1. Cerrar EVO-000 y confirmar referencia limpia.
2. Abrir **EVO-101 Mapper Update** como primer desarrollo funcional. Preparar matriz de forma de método, plan de miembros y reglas de null/ownership; Dado DTO válido y entidad existente, cuando se mapea, entonces conserva identidad, exclusiones y cambios permitidos. Estimar únicamente tras revisar código real.
3. Tras aprobar su API, implementar test negativo y positivo, ampliar extracción/modelo/emisión, verificar rutas de creación previas y consumidor empaquetado. Documentar aceptación y analizar benchmark. PR independiente.
4. Si el resultado es satisfactorio, abrir EVO-102 para expresiones LINQ agnósticas; no bloquear 101 con proyecciones complejas ni hacer cambios de acceso a datos.
5. Revaluar el siguiente bloque con un caso real de Arquitectura antes de aprobar nuevas APIs. Si un caso de uso de Mediator/Contracts exige adelantar una tarea, registrar el cambio de orden y respetar sus dependencias.

### 7.3 Registro de seguimiento

Registro al 26-12-2026 (publicación verificada de las dos primeras oleadas funcionales). Los EVO no enumerados permanecen como propuestas o sujetos a sus condiciones. Los incrementos parciales publicados no cierran automáticamente su EVO padre. No se han rebajado gates ni introducido EF/ORM. No se anuncian mejoras de rendimiento sin medición.

| ID | Estado | Issue | PR | Commit / CI | Versión/tag | Observaciones |
|---|---|---|---|---|---|---|
| EVO-000 | Cerrada | [#206](https://github.com/sergteje/ResulTus/issues/206), [#207](https://github.com/sergteje/ResulTus/issues/207) | [#209](https://github.com/sergteje/ResulTus/pull/209), [#208](https://github.com/sergteje/ResulTus/pull/208) | [CI 51885260916](https://github.com/sergteje/ResulTus/actions/runs/51885260916) | — | Auditoría de referencia integrada y CI verde. |
| EVO-101 | Publicada | [#212](https://github.com/sergteje/ResulTus/issues/212) | [#219](https://github.com/sergteje/ResulTus/pull/219) | [CI 51885260916](https://github.com/sergteje/ResulTus/actions/runs/51885260916) | Mapper 1.2.0 / SG 1.2.0 | Mapping Update; medición pendiente. |
| EVO-201 | Publicada | [#213](https://github.com/sergteje/ResulTus/issues/213) | [#217](https://github.com/sergteje/ResulTus/pull/217) | [CI 51885260916](https://github.com/sergteje/ResulTus/actions/runs/51885260916) | Mediator 1.10.0 / SG 1.11.0 | Selección de módulos. |
| EVO-301a | Publicada | [#214](https://github.com/sergteje/ResulTus/issues/214) | [#218](https://github.com/sergteje/ResulTus/pull/218) | [CI 51885260916](https://github.com/sergteje/ResulTus/actions/runs/51885260916) | Validation 1.9.0 | Informes enriquecidos. |
| EVO-301b | Publicada | [#221](https://github.com/sergteje/ResulTus/issues/221) | [#223](https://github.com/sergteje/ResulTus/pull/223) | [CI 51885260916](https://github.com/sergteje/ResulTus/actions/runs/51885260916) | Validation 1.9.0 | Selección explícita de propiedades DataAnnotations. |
| EVO-401a | Publicada | [#215](https://github.com/sergteje/ResulTus/issues/215) | [#216](https://github.com/sergteje/ResulTus/pull/216) | [CI 51885260916](https://github.com/sergteje/ResulTus/actions/runs/51885260916) | Collections 1.9.0 | TraverseAll; rendimiento no medido. |
| EVO-602 | Publicada | [#220](https://github.com/sergteje/ResulTus/issues/220) | [#225](https://github.com/sergteje/ResulTus/pull/225) | [CI 51906445221](https://github.com/sergteje/ResulTus/actions/runs/51906445221) | Extensions 1.9.0 | Combine y LINQ; merge fc6f596. |
| EVO-202 | Publicada | [#222](https://github.com/sergteje/ResulTus/issues/222) | [#226](https://github.com/sergteje/ResulTus/pull/226) | [CI 51907471465](https://github.com/sergteje/ResulTus/actions/runs/51907471465) | Mediator 1.10.0 / SG 1.11.0 | Pruebas adicionales de cobertura; CI íntegra verde. |
| EVO-401b | Publicada | [#229](https://github.com/sergteje/ResulTus/issues/229) | [#230](https://github.com/sergteje/ResulTus/pull/230) | [CI 51906940108](https://github.com/sergteje/ResulTus/actions/runs/51906940108) | Collections 1.9.0 | Paridad typed: Partition, AllSucceeded y TryFirstFailure. |
| EVO-701a | Publicada | [#224](https://github.com/sergteje/ResulTus/issues/224) | [#231](https://github.com/sergteje/ResulTus/pull/231) | [CI 51907583325](https://github.com/sergteje/ResulTus/actions/runs/51907583325) | Analyzers 1.9.1 | Corrección de falso positivo de assertions unitarias. |
| EVO-302a | Publicada | [#227](https://github.com/sergteje/ResulTus/issues/227) | [#232](https://github.com/sergteje/ResulTus/pull/232) | [CI 51907009345](https://github.com/sergteje/ResulTus/actions/runs/51907009345) | Contracts 1.2.0 | Contexto y cultura por ejecución; no incluye propagación a hijos ni dependencias. |
| EVO-102a | Publicada | [#228](https://github.com/sergteje/ResulTus/issues/228) | [#233](https://github.com/sergteje/ResulTus/pull/233) | [CI 51907053967](https://github.com/sergteje/ResulTus/actions/runs/51907053967) | Mapper 1.2.0 / SG 1.2.0 | Proyección estructural escalar; sin ORM. |
| EVO-506c | Publicada | [#234](https://github.com/sergteje/ResulTus/issues/234) | [#237](https://github.com/sergteje/ResulTus/pull/237) | [CI 51907682379](https://github.com/sergteje/ResulTus/actions/runs/51907682379) | AspNetCore 1.12.0 | DTOs de página/cursor; sin consultas implícitas. |
| EVO-603a | Publicada | [#236](https://github.com/sergteje/ResulTus/issues/236) | [#238](https://github.com/sergteje/ResulTus/pull/238) | [CI 51907719719](https://github.com/sergteje/ResulTus/actions/runs/51907719719) | Serialization 1.10.0 | Strict Error JSON opt-in; Union se entregó por separado en EVO-603b. |
| EVO-505a | Publicada | [#235](https://github.com/sergteje/ResulTus/issues/235) | [#239](https://github.com/sergteje/ResulTus/pull/239) | [CI 51907767684](https://github.com/sergteje/ResulTus/actions/runs/51907767684) | HttpClient 1.10.0 | Streaming de descarga a destino del consumidor; no incluye upload. |
| EVO-402a | Publicada | [#241](https://github.com/sergteje/ResulTus/issues/241) | [#250](https://github.com/sergteje/ResulTus/pull/250) | [Release 52014424991](https://github.com/sergteje/ResulTus/actions/runs/52014424991) | Collections 1.10.0 | Procesamiento paralelo collect acotado. |
| EVO-303a | Publicada | [#242](https://github.com/sergteje/ResulTus/issues/242) | [#249](https://github.com/sergteje/ResulTus/pull/249) | [Release 52011019193](https://github.com/sergteje/ResulTus/actions/runs/52011019193) | Contracts.SourceGenerators 1.2.0 | Contratos genéricos top-level. |
| EVO-203a | Publicada | [#243](https://github.com/sergteje/ResulTus/issues/243) | [#251](https://github.com/sergteje/ResulTus/pull/251) | [Release 52014424991](https://github.com/sergteje/ResulTus/actions/runs/52014424991) | Mediator 1.11.0 / SG 1.12.0 | Pipelines opt-in de streaming. |
| Feedback async recovery | Publicada | [#247](https://github.com/sergteje/ResulTus/issues/247) | [#248](https://github.com/sergteje/ResulTus/pull/248) | [Release 51982015495](https://github.com/sergteje/ResulTus/actions/runs/51982015495) | Extensions 1.9.0 | RecoverResultAsync; incluido en recuperación #254 sin reupload. |
| Feedback async core | Publicada | [#246](https://github.com/sergteje/ResulTus/issues/246) | [#255](https://github.com/sergteje/ResulTus/pull/255) | [Release 52011019193](https://github.com/sergteje/ResulTus/actions/runs/52011019193) | ResulTus 1.9.0 | TryResultAsync y TryResultValueTaskAsync. |
| Feedback async extensions | Publicada | [#246](https://github.com/sergteje/ResulTus/issues/246) | [#256](https://github.com/sergteje/ResulTus/pull/256) | [Release 52014424991](https://github.com/sergteje/ResulTus/actions/runs/52014424991) | Extensions 1.10.0 | BindAsync y RequireValue. |
| EVO-603b | Publicada | [#245](https://github.com/sergteje/ResulTus/issues/245) | [#252](https://github.com/sergteje/ResulTus/pull/252) | [Release 52014424991](https://github.com/sergteje/ResulTus/actions/runs/52014424991) | Union 0.3.0 | JSON estricto opt-in. |
| EVO-103a | Publicada | [#257](https://github.com/sergteje/ResulTus/issues/257) | [#261](https://github.com/sergteje/ResulTus/pull/261) | [Release 52014424991](https://github.com/sergteje/ResulTus/actions/runs/52014424991) | Mapper 1.3.0 / SG 1.3.0 | Cobertura estricta de destino. |
| EVO-604a | Publicada | [#258](https://github.com/sergteje/ResulTus/issues/258) | [#262](https://github.com/sergteje/ResulTus/pull/262) | [Release 52014424991](https://github.com/sergteje/ResulTus/actions/runs/52014424991) | Union 0.3.0 | Operadores funcionales activos. |
| EVO-405a | Publicada | [#259](https://github.com/sergteje/ResulTus/issues/259) | [#263](https://github.com/sergteje/ResulTus/pull/263) | [Release 52014424991](https://github.com/sergteje/ResulTus/actions/runs/52014424991) | Workflow 0.4.0 | Subworkflows secuenciales reutilizables. |
| EVO-403a | Publicada | [#264](https://github.com/sergteje/ResulTus/issues/264) | [#269](https://github.com/sergteje/ResulTus/pull/269) | [Release 52014424991](https://github.com/sergteje/ResulTus/actions/runs/52014424991) | Collections 1.10.0 | Lotes incrementales acotados con offsets. |
| EVO-506a | Publicada | [#265](https://github.com/sergteje/ResulTus/issues/265) | [#271](https://github.com/sergteje/ResulTus/pull/271) | [Release 52014424991](https://github.com/sergteje/ResulTus/actions/runs/52014424991) | AspNetCore 1.13.0 | Metadata explícita de endpoints Result. |
| EVO-305a | Publicada | [#266](https://github.com/sergteje/ResulTus/issues/266) | [#272](https://github.com/sergteje/ResulTus/pull/272) | [Release 52014424991](https://github.com/sergteje/ResulTus/actions/runs/52014424991) | Validation.FluentValidation 1.10.0 | Selección de reglas y contextos por llamada. |
| EVO-103b | Publicada | [#267](https://github.com/sergteje/ResulTus/issues/267) | [#273](https://github.com/sergteje/ResulTus/pull/273) | [Release 52014424991](https://github.com/sergteje/ResulTus/actions/runs/52014424991) | Mapper 1.3.0 / SG 1.3.0 | Cobertura estricta del origen. |
| EVO-204a | Publicada | [#270](https://github.com/sergteje/ResulTus/issues/270) | [#274](https://github.com/sergteje/ResulTus/pull/274) | [Release 52014424991](https://github.com/sergteje/ResulTus/actions/runs/52014424991) | Mediator 1.11.0 / SG 1.12.0 | Notificaciones secuenciales collect opt-in. |
| EVO-605a | Publicada | [#268](https://github.com/sergteje/ResulTus/issues/268) | [#275](https://github.com/sergteje/ResulTus/pull/275) | [Release 52017954541](https://github.com/sergteje/ResulTus/actions/runs/52017954541) | Union.SourceGenerators 0.3.0 | Uniones genéricas top-level. |

### 7.4 Evidencia de publicación y compatibilidad

- Primera oleada de 12 versiones: [PR #244](https://github.com/sergteje/ResulTus/pull/244) y [Release 51941983600](https://github.com/sergteje/ResulTus/actions/runs/51941983600) con cinco recibos Created; recuperación de las siete versiones nunca intentadas en [PR #254](https://github.com/sergteje/ResulTus/pull/254) y [Release 51982015495](https://github.com/sergteje/ResulTus/actions/runs/51982015495). Todos los paquetes, tags y releases públicos verificados; sin reintentar subidas Created.
- Segunda oleada funcional, 13 versiones en tres manifiestos dependientes: [#277](https://github.com/sergteje/ResulTus/pull/277), [Release 52011019193](https://github.com/sergteje/ResulTus/actions/runs/52011019193), cuatro primeros; [#278](https://github.com/sergteje/ResulTus/pull/278), [Release 52014424991](https://github.com/sergteje/ResulTus/actions/runs/52014424991), ocho dependientes; [#279](https://github.com/sergteje/ResulTus/pull/279), [Release 52017954541](https://github.com/sergteje/ResulTus/actions/runs/52017954541), Union.SourceGenerators final. Las tres CI de main y los 13 recibos Created, archivos públicos exactos, restauraciones solo NuGet.org, mirrors y tags verificados. Los retrasos de indexación de Mapper.SourceGenerators y Union.SourceGenerators se recuperaron con reintentos solo de verificación, nunca de subida.
- Referencia publicada `57b024cc7715b32a5af09c18e9cb8912619639de`, [CI 52017954630](https://github.com/sergteje/ResulTus/actions/runs/52017954630) verde. [Issue #276](https://github.com/sergteje/ResulTus/issues/276) y su [acta ODD](odd/tasks/issue-276-evolution-wave2-release.md) trazan la aceptación y el avance independiente de baselines públicas. Las versiones de la tabla inicial quedan como referencia histórica, no como última versión.


### 7.5 Tercera iteración — backlog original (registro histórico)

Issues creadas tras contrastar el ecosistema publicado con `sergteje/Arquitectura` en su commit `f4a6a990`. La necesidad concreta de múltiples validadores, mapping fallible y presencia explícita debe confirmarse con escenarios de consumidor antes de congelar cada API. La tabla conserva las prioridades y validaciones propuestas al abrir las issues; los resultados efectivos se registran en §7.6. No constituye una lista de trabajo aún abierto.

| Prioridad orientativa | Incremento | Issue | Dependencia o validación |
|---|---|---|---|
| Alta | Varios validadores por petición | [#283](https://github.com/sergteje/ResulTus/issues/283) | Validar registro y mapper existentes en Arquitectura. |
| Alta | Mapping fallible con Result | [#284](https://github.com/sergteje/ResulTus/issues/284) | Creación de destino; primera falla y excepciones preservadas. |
| Alta | Presencia explícita para actualizaciones | [#285](https://github.com/sergteje/ResulTus/issues/285) | Acordar contrato ausente/null/valor con consumidor real. |
| Alta | Assertions para informes | [#288](https://github.com/sergteje/ResulTus/issues/288) | Inventariar API; validar lectores de importación. |
| Media | Contratos generados anidados | [#286](https://github.com/sergteje/ResulTus/issues/286) | Mantener diagnósticos existentes. |
| Media | Observación de Workflow | [#287](https://github.com/sergteje/ResulTus/issues/287) | Acordar semántica y validar workflow de Arquitectura. |
| Media | Límites por llamada para HTTP tipado | [#289](https://github.com/sergteje/ResulTus/issues/289) | Evaluar valor sobre MaxResponseContentBufferSize y límites existentes. |
| Media | Análisis de resultados locales ignorados | [#290](https://github.com/sergteje/ResulTus/issues/290) | Análisis de flujo con pruebas negativas. |
| Media | Code fix seguro para RESULT004 | [#291](https://github.com/sergteje/ResulTus/issues/291) | Solo transformaciones que preserven semántica. |
| Media | Uniones generadas anidadas | [#292](https://github.com/sergteje/ResulTus/issues/292) | Partir de los genéricos top-level ya publicados. |
| Media | Contexto de validación en hijos | [#293](https://github.com/sergteje/ResulTus/issues/293) | Coordinar con contratos anidados #286. |
| Condicionada | Correlación de Workflow | [#294](https://github.com/sergteje/ResulTus/issues/294) | Diseñar después de la observación #287. |

### 7.6 Tercera oleada — integración comprobada y publicación

Registro de cierre de las doce issues aprobadas #283–#294 en el alcance propio de ResulTus (todas las PRs de implementación integradas y CI de main exacta verde). Los incrementos parciales no cierran automáticamente el EVO padre. Las evaluaciones sin nueva API no requieren nuevas versiones. No se afirma adopción ni rendimiento sin medición.

| Incremento | Issue | PR / commit | CI de main exacta | Versión de entrega | Resultado y límites |
|---|---|---|---|---|---|
| EVO-304 | [#283](https://github.com/sergteje/ResulTus/issues/283) | [#298](https://github.com/sergteje/ResulTus/pull/298), `a480c95` | [CI 52164268650](https://github.com/sergteje/ResulTus/actions/runs/52164268650) | Contracts.Mediator 1.2.1 | Composite ordenado, stop-first/collect-all; consumido mediante DI y scope real en fixture empaquetada. Aceptación externa delegada. |
| EVO-104a | [#284](https://github.com/sergteje/ResulTus/issues/284) | [#296](https://github.com/sergteje/ResulTus/pull/296), `ac505d9` | [CI 52304610697](https://github.com/sergteje/ResulTus/actions/runs/52304610697) | Mapper 1.4.0 / Mapper.SourceGenerators 1.4.0 | Mapping fallible con Result, short-circuit antes de construcción, parámetros de constructor y miembros directos/configurados; formas no soportadas diagnosticadas; no cierra todo el EVO padre. |
| EVO-103c | [#285](https://github.com/sergteje/ResulTus/issues/285) | [#306](https://github.com/sergteje/ResulTus/pull/306), `035c80f` | [CI 52297707878](https://github.com/sergteje/ResulTus/actions/runs/52297707878) | — | Evaluación y regresión de presencia ausente/null/valor con MapCondition/MapSkipNull existentes; sin API, paquete ni release independiente. |
| EVO-303b | [#286](https://github.com/sergteje/ResulTus/issues/286) | [#305](https://github.com/sergteje/ResulTus/pull/305), `63e3ee6` | [CI 52311399223](https://github.com/sergteje/ResulTus/actions/runs/52311399223) | Contracts.SourceGenerators 1.3.1 | Validadores anidados accesibles, contenedores parciales, aridad y constraints; composición genérica o inyectada condicionada. |
| EVO-405b | [#287](https://github.com/sergteje/ResulTus/issues/287) | [#303](https://github.com/sergteje/ResulTus/pull/303), `5200ab8` | [CI 52315318522](https://github.com/sergteje/ResulTus/actions/runs/52315318522) | Workflow 0.5.0 | Observación por ejecución opt-in, paths estables, compensaciones y recuperación; sin cambio en ruta ordinaria. |
| EVO-706a | [#288](https://github.com/sergteje/ResulTus/issues/288) | [#297](https://github.com/sergteje/ResulTus/pull/297), `940341a` | [CI 52164203317](https://github.com/sergteje/ResulTus/actions/runs/52164203317) | Testing 1.11.0 | Aserciones de filas indexadas e informes: error tipado/null, orden/duplicados y cancelación; prueba de importación propia de ResulTus. Aceptación externa delegada. |
| EVO-505b | [#289](https://github.com/sergteje/ResulTus/issues/289) | [#304](https://github.com/sergteje/ResulTus/pull/304), `a839301` | [CI 52300911082](https://github.com/sergteje/ResulTus/actions/runs/52300911082) | — | Límites HTTP existentes confirmados; no nuevo overload sin un caso concreto, regresión y documentación; sin publicación propia. |
| EVO-701b | [#290](https://github.com/sergteje/ResulTus/issues/290) | [#301](https://github.com/sergteje/ResulTus/pull/301), `fb3b187` | [CI 52325010423](https://github.com/sergteje/ResulTus/actions/runs/52325010423) | Analyzers 1.10.0 | RESULT010 informativo, análisis local conservador, sin alterar IDs/severidades previos. |
| EVO-702a | [#291](https://github.com/sergteje/ResulTus/issues/291) | [#309](https://github.com/sergteje/ResulTus/pull/309), `b43d087` | [CI 52335384887](https://github.com/sergteje/ResulTus/actions/runs/52335384887) | Analyzers 1.10.0 | Code fix seguro y opt-in para RESULT004, rebind y preservación de semántica; sin nuevo NuGet o dependencia runtime. |
| EVO-605b | [#292](https://github.com/sergteje/ResulTus/issues/292) | [#302](https://github.com/sergteje/ResulTus/pull/302), `fb8f637` | [CI 52329083874](https://github.com/sergteje/ResulTus/actions/runs/52329083874) | Union.SourceGenerators 0.4.0 | Uniones anidadas en contenedores parciales, constraints y diagnósticos; top-level sin cambio. |
| EVO-302b | [#293](https://github.com/sergteje/ResulTus/issues/293) | [#299](https://github.com/sergteje/ResulTus/pull/299), `d0a3cc6` | [CI 52307862975](https://github.com/sergteje/ResulTus/actions/runs/52307862975) | Contracts 1.3.1 | Contexto/cultura en reglas hijas fluidas y colecciones, cachés independientes; validadores de interfaz/generados permanecen sin contexto. |
| EVO-705a | [#294](https://github.com/sergteje/ResulTus/issues/294) | [#307](https://github.com/sergteje/ResulTus/pull/307), `1f6fd94` | [CI 52319731424](https://github.com/sergteje/ResulTus/actions/runs/52319731424) | Workflow 0.5.0 | Correlación Activity opt-in, datos acotados, sin spans/exportador nuevos ni información sensible. |

**Evidencia de publicación:** [#310](https://github.com/sergteje/ResulTus/issues/310), [acta ODD](odd/tasks/issue-310-evolution-wave3-release.md) y corrección de dependencia [#313](https://github.com/sergteje/ResulTus/issues/313) ([acta](odd/tasks/issue-313-contracts-public-dependency.md)). Los paquetes permanecen independientes, sin EF/ORM. Las nueve identidades quedan entregadas en seis versiones originales verificadas y tres correctivas. [Release de primera tanda 52339436291](https://github.com/sergteje/ResulTus/actions/runs/52339436291), [segunda tanda 52351951438](https://github.com/sergteje/ResulTus/actions/runs/52351951438), [corrección Contracts 52370460174](https://github.com/sergteje/ResulTus/actions/runs/52370460174) y [dependientes correctivos 52374930389](https://github.com/sergteje/ResulTus/actions/runs/52374930389) conservan recibos Created, comparación exacta del archivo público, restauración/ejecución solo NuGet.org, mirror, tags exactos y releases no draft de las nueve entregas efectivas. Contracts 1.3.0 conserva su tag/release y prueba histórica, pero la comprobación inicial de tipos no detectó el grafo defectuoso. Contracts.Mediator 1.2.0 y Contracts.SourceGenerators 1.3.0 obtuvieron Created y sus archivos públicos coinciden con candidatos, pero fallaron el consumo real y nunca se finalizaron con mirror/tag/release; son versiones inmutables supersedidas, no verificadas plenamente. No se repitió ninguna subida Created. Las dos versiones correctivas dependientes se publicaron por un manifiesto nuevo limitado a versiones nunca intentadas, tras verificar Contracts 1.3.1. Los seis baselines existentes se avanzan en la PR de mantenimiento posterior con CI y prueba negativa obligatorias.

**Aceptación externa:** el propietario ha indicado expresamente «Sin tocar arquitectura ya lo haré yo o dot». Se cierra el alcance de ResulTus con sus pruebas unitarias, compiladores, consumidores empaquetados y AOT del repositorio. La adopción/medición en Arquitectura queda delegada, no se ha ejecutado ni se afirma realizada. Los EVO condicionados o no iniciados de las fases 1–6 conservan las condiciones originales; no se amplía el alcance tras el cierre de las issues aprobadas.

## 8. Referencias y gobierno de cambios

- [ECOSYSTEM.md](ECOSYSTEM.md): visión y límites de largo plazo.
- [AGENTS.md](AGENTS.md): ODD, pruebas, documentación, performance y source control.
- [Especificación del Core](odd/specs/result-core.md), [validación](odd/specs/contracts-validation.md) y [versionado](odd/specs/versioning.md).
- [Performance Charter](docs/performance.md), [compatibilidad de compiladores](docs/compiler-compatibility.md), [guía de release y recuperación](scripts/ReleaseVerification/README.md).
- [NuGet release batches](.github/release-batches/README.md) y [CI](.github/workflows/ci.yml).
- Los README locales `src/<Package>/README.md` y los tests son la autoridad de la funcionalidad existente a comprobar antes de cada tarea.

**Criterio final:** un paquete debe evolucionar por una necesidad demostrada, no por la longitud de este backlog. Cuando una propuesta solape una capacidad existente, resulte incompatible con las garantías de ResulTus o no aporte valor medible, descartarla o reducirla antes de cambiar código. El propietario conserva la decisión de prioridad, merge y publicación.
