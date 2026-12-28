# AGENTS.md

## What this is

Convention (reflection) tests, standards section 25: entity, model, service and controller rules turned into failing tests. Kept apart from
`WebsiteApi.Tests` so a convention break reads as exactly that. step 13. Adapted from the reference app's `Assemblies.cs` and four
`*ConventionTests.cs`, then tightened and extended for this repo.

## Layout

```
Assemblies.cs                 the assemblies and type sets every test walks (controllers, actions, IModels, services) and AssertNone
ControllerConventionTests.cs  sections 15-16: summary, permission attribute, parameters, verbs and names, anonymous actions, routes
ModelConventionTests.cs       sections 9 and 18: no entity in a model, MaxLength, EnumDataType, NodaTime ranges, ReadOnly, enums from Domain.Types
ServiceConventionTests.cs     sections 8 and 13: [ScopedLifetime], no duplicate DI, no verbose names, installers
DataConventionTests.cs        sections 3-5: the context builds, keys, string lengths, MaxLengthValues, DbSets, enum placement
GlobalUsings.cs
```

## Where this follows and departs from standards section 25

| Standard row | Here |
|---|---|
| every action has `[SwaggerOperation]` | `EveryAction_HasASwaggerSummary` |
| every action has `[HasPermission]` or `[HasPermissionSkipValidate]` | `EveryAction_HasAPermissionAttribute`; the skip is limited to a **named list** (9 actions) by `OnlyTheNamedActions_SkipThePermissionCheck`, and `EveryNamedException_StillExists` stops the list going stale |
| every parameter `[Required]` + `From*` | `EveryParameter_IsRequired_AndHasABindingSource`, **no exceptions** (the reference app allowed an optional query default and `IFormFile`; this repo has neither) |
| reference-type parameters are `IModel`/`ISearchCriteria`; `ISearchCriteria` is `[FromQuery]`; no `[FromBody]` on GET | the three tests of those names |
| verb and name prefix; `CheckControllerActions` | `ActionNames_MatchTheirVerb`, `DefaultApiResponses_CoverEveryAction` |
| route path constants lowercase; `*NoReturn` return `Task<ActionResult>` | as named |
| model rules (`FrameworkValidateUiEfModels`, `TestModelStrings`, `TestModelsEnums`, `NoDuplicateEnumNames`, `TestLocalDateRangeAttribute`, read-only rules, `[AutoTrim]`) | `ModelConventionTests` |
| `Verify_Services_Have_ScopedLifetime`, `ValidateNoExtraDependencyInjectionParams`, `Validate_ServicesNotVerboseNames`, installers parameterless | `ServiceConventionTests` |
| every context builds | `DataConventionTests.TheContextBuilds` |
| no path sends without `CanContact` | `ServiceConventionTests.OnlyTheDeliveryService_CanHoldAMessageSender`: only `MessageDeliveryService` may take an `IMessageSender`/selector. The behavioural half is in the dispatch and delivery service tests |
| `ApiSpecTest` | lives in `WebsiteApi.Tests` (it needs the running host) |

Additions beyond the table, all specific to this API: only the six **named anonymous actions** may be anonymous (`OnlyTheNamedActions_AreAnonymous`) and each is
rate-limited; the webhook actions are `[NoErrorBody]`, parameterless and hidden from Swagger; every controller has a `[SwaggerTag]`, a `[Route]` and an
`internal const ControllerMainPath`; no action takes or returns a database entity; a model's enums come from `Domain.Types`.

**Adding an anonymous endpoint or a `[HasPermissionSkipValidate]` action fails these tests until its name is added to the list in
`ControllerConventionTests` on purpose.** That is the point; do not make the list a wildcard.

## Deviations (do not fix these back)

- **Hand-rolled reflection, not `Nullref.Common.FluentReflection`.** The standard asks for the fluent API; the package is not in the local package cache and was not
  pinned in this repo when step 13 was written, so the tests use plain reflection as the reference app does. Convert when the package is available; the rules do not change.
- **Enums.** The reference app's "enums live in Domain.Types with a Constants suffix" test failed on `DeliveryOutcome` (an internal result code in the service layer, not a
  model type). It is replaced by three narrower tests: Domain.Types enums end in `Constants`, DataStorage declares no enum, and no **model** property uses an enum from
  outside Domain.Types.

## Findings these tests would have raised, fixed in the step 13 commit

Found by reading the code against the rules (nothing was run): `OptOutService.OptOut` repeated its service's noun (renamed `Apply`); `ProspectModel.OwnerName`,
`ProspectListModel.OwnerName`, `CreateProspectModel.Npi` and `WriteProspectModelBase.StateCode` had no `[MaxLength]`; `MessageModel`'s three optional timestamps had no
`[LocalDateTimeRange]`; `FollowUpTaskListQueryModel.View` had no `[EnumDataType]`.

## Known gaps / verification status

- **Nothing here has been compiled, restored or run** (no .NET SDK was available). A rule that cannot be checked by reading (for example whether `ISearchCriteria` and
  `PagingCriteriaModel` behave as the reference app copy assumes) is untested until the first run.
- Expect the first run to find more than the list above: the model and service rules were checked by a text scan of the sources, not by reflection, so anything an attribute
  declared on a base class or a convention the scan did not model can still fail. A failure is a finding to fix in the code; do not add it to a skip list unless there is a reason to write beside it.
