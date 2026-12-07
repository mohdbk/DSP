# Commercial Agency Services: Business Requirements Extracted from the OutSystems Export

Services covered:

1. **Register Commercial Agency** (قيد وكالة تجارية). Old portal: `/Agencies/Issuance`. Service key `Agency_Issuance` (Id 112).
2. **Renew Registration of Commercial Agency** (تجديد قيد وكالة تجارية). Old portal: `/Agencies/Renewal`. Service key `Agency_Renewal` (Id 113).

Source analysed: `outsystems-code/xml/<Module>/<Module>.xml` (decoded OML) and `outsystems-code/eservices_schema.sql`.

**How to read this report.** Every statement is tagged:

- **[V]**: verified directly in the source. The module and element are named so the statement can be checked.
- **[I]**: inferred from names, ordering or context. Not proven.
- **[DB]**: the value is configured as data in database tables. The data is not in the export, so only the structure is known.

---

## 0. Sources and an important caveat about the schema file

- **[V]** `eservices_schema.sql` is a UTF-16 script of 524 `CREATE TABLE` statements for catalog `outsystems_production_eservices`. It contains **no agency tables**. It has no `AGENCY`, `PRINCIPAL`, `PRODUCT` or `ACTIVITYEMIRATE` tables, and no `OSUSR_*` prefix that belongs to `MOE_Agencies_CS`. The agency data model therefore lives in another catalog or database. The only definition available for it is the `MOE_Agencies_CS` OML entities, which are used for section A below.
- **[V]** The schema file **does** contain the shared platform tables that the agency services depend on. Where they matter, their columns are cited below:
  - `OSUSR_T9N_*`: `MOE_CommonDef_CS` configuration, for example ExtProcessDef, ExtActivityDef, DocumentDef, Lookup, PaymentServiceCodes, NotificationTemplate and Configuration.
  - `OSUSR_IM3_*`: `MOE_Common_CS` runtime data, for example Request, Task, Organization, Certificate and Payment.
- **[V]** The schema file contains **no data**. Its only `INSERT` statements are inside triggers. As a result, the following are not available anywhere in the export:
  - fee amounts
  - document definitions (names, mandatory flags)
  - SLA values
  - notification texts
  - per-step status labels
  - configuration values

Modules used:

| Module | Role (verified by content) |
|---|---|
| `MOE_Agencies_CS` | Entities, static entities, all server logic (create record, renew, certificates, timers' logic, payment lines) |
| `MOE_Agencies_WF` | BPT processes (`AgencyIssuanceWF`, `AgencyRenewalWF`, …) and timers |
| `MOE_Agencies_BL` | Submit/launch request actions (`Agency_Request_SubmitRequest`) |
| `MOE_Agencies_CW` | Reusable UI blocks: the shared request form (`AgencyRequestForm`) and its tab blocks, validations, messages (EN/AR) |
| `Agencies` / `AgenciesAdmin` | Portal / back-office screens (`Issuance`, `Renewal` screens host `AgencyRequest` block with `ServiceId`) |
| `MOE_CommonDef_CS` | Platform static keys: ServiceKey, RequestStatusKey, DocumentDefKey, LookupType/LookupKey, PaymentCodeKeys, NotificationKey, ConfigurationKey, CertificateDefKey, TaskAction, FormTab/FormTabSection |
| `MOE_Common_CS` | Request lifecycle, reference-number generation, certificate engine, notifications |

---

## A. Data model of a commercial agency record

### A.1 Shape of the model **[V]** (`MOE_Agencies_CS` entities)

```
Organization (the AGENT = UAE entity, platform table OSUSR_IM3_ORGANIZATION)
  └─ OrganizationVersion (snapshot of the entity)                         ◄── Agency.OrganizationVersionId
Agency (current state of a registration, "تفاصيل الوكالة")
  ├─ Principal*        (principals / foreign companies,  "الموكل / الفرع / الموزع")
  ├─ Product*          (products & services with trade names)
  ├─ ActivityEmirate*  (emirates where the agency is active)
  └─ AgencyHistory*    (immutable snapshot per approved transaction)
        ├─ PrincipalHistory*, ProductHistory*, ActivityEmirateHistory*, OrganizationOwnerHistory*
OrganizationOwner*  (agent's owners, per Organization, "تفاصيل إضافية عن الوكيل")
Request (platform) ─ AgencyRequest (1:1, Id = RequestId)
        ├─ PrincipalRequest*, ProductRequest*, ActivityEmirateRequest*, OrganizationOwnerRequest*
        └─ AgencyUpdatingInfoRequest* (which sections an amendment changes)
```

There are three layers:

- **Request layer.** `*Request` entities hold what the applicant submitted.
- **Live layer.** `Agency`, `Principal`, `Product` and `ActivityEmirate` hold the current state.
- **History layer.** `*History` entities hold one snapshot for each approved transaction (issuance, renewal, amendment, expiry, suspension, cancellation). **[V]** The snapshot is written by `SaveAgencyHistory`. Several actions call it: `CreateIssuanceRecord`, `UpdateAgencyByRequestId` (used by renewal), `MarkAgenciesAsExpired`, `StopExpiredAgenciesAfterGracePeriod` and `CancelExpiredAgenciesAfterGracePeriod`.

**[V] What the model does NOT contain.** It has no agency type (exclusive, distribution or representation). It has no agreement start or end dates and no contract term field. The contract term is captured only as an attachment, `Agency_LetterFromPrincipalSpecifyingContractTerm` in section `Agency_TermOfContract`. There is no trade-licence field on the agency itself: the licence belongs to the Organization (agent entity).

### A.2 `Agency` (Description "تفاصيل الوكالة") **[V]**

| Attribute | Type | Mand. | Meaning / notes |
|---|---|---|---|
| Id | Long Integer (auto) | Y | |
| OrganizationVersionId | FK → OrganizationVersion (MOE_Common_CS) | | The **agent** (الوكيل), a snapshot of the UAE entity |
| IssuanceDate | Date | | Registration date (تاريخ قيد الوكالة) |
| IssuanceExpiryDate | Date | | Registration expiry (تاريخ انتهاء قيد الوكالة) |
| EntryNumber | Integer | | **Registration number** (رقم القيد) |
| StatusId | FK → AgencyStatus | Y | Registration status |
| OldestModificationDate | Date | | Date of the oldest unregistered change (used for amendment-delay fine) |
| MovingOrganizationDate | DateTime | | Date the registration was moved to another agent |
| CancellationDate | Date | | |
| Capital | Decimal | | Agent capital in AED (رأس المال بالدرهم) |
| IsStatusChangedByAdmin | Boolean | | |
| ChangeStatusReason | Text | | |
| IsCompleted | Boolean | | Data completeness flag (migrated records may be incomplete; incomplete agencies must be amended before renewal) |
| LatestRenewalDate | Date | | Set to now on renewal |
| IsOriginalContractInArabic | Boolean | | |
| CancelationTypeId | FK → Lookup | | e.g. system cancellation (`General_CancelationType_System`) |
| CancellationNotes | Text | | |
| ArabicContractAttestMOJId | FK → MOJ (MOE_MOJ_Integration) | | Arabic contract notarised at Ministry of Justice |
| ArabicContractAttestMOFAId | FK → MOFAData (MOE_MOFAIC_Integrations) | | Arabic contract attested by MOFA |
| OriginalContractAttestMOFAId | FK → MOFAData | | Original-language contract attested by MOFA |
| CreatedDate, ModifiedDate, IsDeleted, Mig_Id | audit / migration | | |

`AgencyHistory` has the same business attributes as `Agency` plus `AgencyId` and `EnableUpdate`, which means "renewal with amendment". Its MOJ/MOFA attribute names differ slightly: `ArabicContractMOJId` and `ArabicContractMOFAId`. **[V]**

### A.3 Child entities **[V]**

`Principal` / `PrincipalHistory` / `PrincipalRequest` (the principal, i.e. the foreign company):

| Attribute | Type | Notes |
|---|---|---|
| Id | **Text** (GUID-like key) | |
| AgencyId / AgencyHistoryId / RequestId | FK | mandatory |
| NameAr, NameEn | Text | principal name AR/EN |
| Email | Email | |
| NationalityId | FK → Lookup (country) | |
| AddressAr, AddressEn | Text | |
| SearchIndexId | FK → SearchIndex | text index used by inquiry/search |

`Product` / `ProductHistory` / `ProductRequest` (products and services):

| Attribute | Type | Notes |
|---|---|---|
| Id | Text | |
| AgencyId … | FK | mandatory |
| CategoryId | FK → Lookup (`Agency_ProductCategory`) | product/service category, set by the **employee** |
| DescriptionAr, DescriptionEn | Text | |
| NameAr, NameEn | Text, **mandatory** | product trade name |
| SearchIndexId | FK → SearchIndex | |

`ActivityEmirate` / `…History` / `…Request` hold the activity area. Each row is `EmirateId` (FK → Lookup emirate, mandatory). When every emirate is selected, the certificate prints "The United Arab Emirates".

`OrganizationOwner` / `…History` / `…Request` hold the agent's owners: `OrganizationId`, `OwnerName`, `OwnerType` (Lookup `Agency_OwnerType`: Individual or Organization), `Nationality` (Lookup), `Address` and `OrganizationLegalFormId` (FK → OrganizationLegalForms; required when the owner is an organization).

`AgencyRequest` (Id = RequestId) holds the request-specific data:

- `EnableUpdate`: renewal combined with amendment.
- `OldestModificationDate`.
- `Capital`.
- `AgencyHistoryId`: the registration being acted on. Used for renewal.
- `TechnicalInspection`: text written by the employee.
- `LegalInspection`: text written by the employee.
- `IsOriginalContractInArabic`.
- `CancellationNotes`.
- The MOJ/MOFA ids.
- `NewOrganizationVersionId`: marked "to be deleted".

`SaveRights` ("قائمة حفظ الحق") is an admin-maintained list of reserved principal names (`PrincipalName`, `PrincipalNameAr`, `SavedReason`). **[I]** It is used as a reference during technical inspection. No automatic check linking it to issuance was found.

### A.4 Static (lookup) values **[V]** (`MOE_Agencies_CS` static entities)

**AgencyStatus** (حالة قيد الوكالة):

| Id | Code | EN | AR | Colour |
|---|---|---|---|---|
| 1 | Active | Active | ساري | #319449 |
| 2 | Expired | Expired | منتهي | #FFCC79 |
| 3 | Cancelled | Cancelled | ملغي | #FF0000 |
| 4 | Revoked | Revoked | مشطوب | #000000 |
| 5 | Suspended | Suspended | موقوف | #29ffff |

**AgencyRenewalType**: 1 Amendment (تعديل), 2 Renewal (تجديد), 3 Amendment With Renewal (تعديل مع تجديد, *inactive*). These values are used only in reports. **[V]**

**AgencyUpdatingInfoType** (which section an amendment changes): 1 Organization, 2 Principal, 3 Products or Services, 4 Agency.

**RegistrationExpiryDateFilters** (back-office filter):

| Code | EN | AR | Value (months) | Active |
|---|---|---|---|---|
| Expired | Expired | منتهي | 0 | no |
| ExpirationDateWithinMonth | Expiration date within a month | تاريخ الانتهاء في خلال شهر | 1 | yes |
| ExpirationDateWithinThreeMonths | Expiration date within 3 months | تاريخ الانتهاء في خلال 3 شهور | 3 | yes |
| ExpirationDateWithinSixMonths | Expiration date within 6 months | تاريخ الانتهاء في خلال 6 شهور | 6 | yes |

**Generic lookups**: table `OSUSR_T9N_LOOKUP`, with columns `NAME`, `NAMEAR`, `CODE`, `LOOKUPTYPEID`, `LOOKUPKEYID` and `PARENTLOOKUPID`. The lookup *types* and *keys* are static. **[V]** (`MOE_CommonDef_CS`) The lookup *values* (labels) are data. **[DB]**

| LookupType (Id) | Known LookupKeys (Id) |
|---|---|
| Agency_ProductCategory (328) | Agency_ProductCategory_Category1..5 (274–278). The real category names are DB data. |
| Agency_OwnerType (318) | Agency_OwnerType_Individual (264), Agency_OwnerType_Organization (265) |
| Agency_ToWhomRequestType (327) | Agency_ToWhom_General (272), Agency_ToWhom_CustomsCircular (273) |
| Agency_InquiryType (334) | Agency_InquiryByPrincipalName (284), Agency_InquiryByTradeName (285) |
| Agency_ConflictType (339), Agency_Conflict_FinalDecision (340), AgencyInspection_CommercialDecision (336) | other services |

Emirates and countries/nationalities are generic platform lookups.

---

## B. Applicant form

### B.1 One shared form, switched by `ServiceId` **[V]**

The portal screens `Agencies/Issuance` and `Agencies/Renewal` both render the `AgencyRequest` block, which renders `RequestBase` and then `AgencyRequestForm` (`MOE_Agencies_CW`). The only difference is the input `ServiceId=Agency_Issuance` or `Agency_Renewal`. The same form also serves Amendment, Cancel, Move and UpdateInfo. Tab names are bilingual and taken from the form widgets:

| # | Tab (EN / AR) | Issuance | Renewal |
|---|---|---|---|
| 1 | Requester Information / بيانات مقدم الطلب | read-only `UserInformation` (logged-in user incl. nationality) | same |
| 2 | Entity Details / تفاصيل المنشأة | select **entity** (`OrganizationSelector`), mandatory | same; then pick the agency |
| 3 | Economic License Data / بيانات الرخصة الاقتصادية | read-only data from **NER** | same |
| 4 | Agency Registration Details / تفاصيل قيد الوكالة | hidden | select the registration + read-only details |
| 5 | Agent Additional Details / تفاصيل إضافية عن الوكيل | editable | read-only (editable only with amendment) |
| 6 | Principal Information / تفاصيل الموكل | editable | read-only (prefilled) |
| 7 | Product and Services / تفاصيل المنتجات والخدمات | editable | read-only (prefilled) |
| 8 | Agency Details / تفاصيل الوكالة | editable | read-only (prefilled) |
| 9 | Attachments / المرفقات | configurable document list | configurable document list |
| 10 | Technical Inspection / الفحص الفني | employee only | n/a |
| 11 | Legal Inspection / الفحص القانوني | employee only | n/a |
| 12 | Payment / الدفع | when pending payment | when pending payment |
| 13 | Service Output / مخرجات الخدمة | after closure | after closure |
| 14 | In Progress Issuance Requests for Same Organization / طلبات قيد وكالة قيد التنفيذ لنفس المنشأة | employee view | n/a |
| 15 | Actions / الإجراءات | employee actions + request history | same |

Rule **[V]**: blocks 5–8 receive `ReadOnly = (ServiceId <> Agency_Issuance) and not Is<Section>Editable`. For renewal, the data is loaded from the latest `AgencyHistory` (`GetLatestAgencyHistory`) and shown read-only. It is saved with `EnableUpdate`/`AmendmentRequest` only when the request is a renewal with amendment.

### B.2 Tab 2: Entity Details (agent) **[V]**

- The dropdown lists only entities that the logged-in user represents. This comes from `GetOrganizationListRefined` (`MOE_Agencies_CS`, SQL `GetOrganizations`). The conditions are listed in D.1.
- Disclaimer text by service:
  - Issuance: "Displays all local established entities".
  - Other services: "Displays all entities with registered agencies".
- If the user has no eligible entity, a popup shows `GetNoOrganizationMessage()`: "You are not a representative of any national entity established within the UAE. Please create an entity so that you can submit the request". The popup links to "Go Add Entity Profile" (الذهاب إلى طلب انشاء ملف منشأة).
- **Renewal only.** A "Commercial agency" (الوكالة التجارية) dropdown lists the entity's registrations. The source is `GetAgenciesByOrganization` with `WithActive=True` and `WithExpired=True`, so active and expired registrations are listed. Validation messages:
  - Empty: "This field is required" / "هذا الحقل مطلوب".
  - Outside the renewal window: "The date of submission of the application must be within 60 days before the expiration date of the registration and up to one year from the expiry date" / "يجب ان يكون تاريخ تقديم الطلب في مدة 60 يوم قبل تاريخ انتهاء القيد وحتى عام من تاريخ الانتهاء".
  - Incomplete migrated agency: "Incomplete agency data, please submit an amendment request …" / "بيانات الوكالة غير مكتملة، برجاء تقديم طلب خدمة تعديل بيانات الوكالة …". The message links to the Amendment service, and a popup blocks submission. `ValidateRequest` refuses submission when `not IsCompletedAgency and Service <> Amendment and not EnableUpdate and Service <> Issuance`.
  - Another in-progress move request on the agency: "You have another ongoing request for service …". This comes from `CheckAgencyHasInProgressMoveRequest`.
  - Client variable `NotAllowedRenewalMessage`: "Renewal is not allowed, kindly contact the agency department at ministry of economy". Popup `ShowRenewalPaymentDisabledMessage2`. **[I]** The exact trigger was not found.
- After the agency is selected, `AgencyRegistrationDetails` shows read-only fields:
  - Registration Number (رقم القيد)
  - Registration Date (تاريخ قيد الوكالة)
  - Issuance Expiry Date (تاريخ انتهاء قيد الوكالة)
  - Status (حالة قيد الوكالة), with a "Click here to renew" link when the status is Expired
  - service-output documents

### B.3 Tab 3: Economic License Data (prefill from NER) **[V]**

On entity selection, `GetOrgInfo` calls `SearchNerOrganization(IssuanceEDCode = code of the entity's issuing economic department, EconomicLicenseNo = Organization.TradeLicense)`. NER is the National Economic Register. `TradeLicenseData` then shows these read-only fields:

- Economic License Number (رقم الرخصة الاقتصادية)
- Issuance ED (جهة إصدار الترخيص)
- Trade Name
- Legal Form (الشكل القانوني)
- License Address (مكان/جهة الإصدار)
- Registration Date (تاريخ التأسيس)
- Issuance Date (تاريخ الإصدار)
- Expiration Date (تاريخ الانتهاء)
- Activities (الأنشطة التجارية)

Fallback messages:

- "Economic license number doesn't exist in the National Economic Register".
- "Data is currently unavailable in the National Economic Register".

### B.4 Tab 5: Agent Additional Details (`AgentAdditionalDetails`) **[V]**

- **Capital** (رأس المال بالدرهم الإماراتي): numeric input, formatted as currency. Tab validity requires `Capital > 0`.
- **Entity Owners** (تفاصيل المالك): at least one row is required ("Add one item at least" / "يجب اضافة عنصر واحد على الاقل"). Each owner has:
  - Owner Name (اسم المالك): mandatory text.
  - Owner Type (نوع المالك): mandatory, Lookup `Agency_OwnerType`.
  - Legal Form (الشكل القانوني): mandatory when the owner type is an organization (`MoralPerson`).
  - Nationality (جنسية المالك): mandatory.
  - Owner Address (عنوان المالك): mandatory.
  - Per-owner attachments (`Attachments` with `ItemId=OwnerId`, tab `Agency_AgentInfoTab`).
- Duplicate message: "This owner is already added, Please add another one".
- Issuance runs with `OverrideDataWithNER = (Service = Issuance)`, so owners and data are pulled from NER. The button "Reset data from NER" (إعادة البيانات من السجل الاقتصادي الوطني) re-syncs them.

### B.5 Tab 6: Principal Information (`PrincipalDetails`) **[V]**

- Info banner: "The main principal must be added in addition to the rest of the principals, if any" / "يجب اضافة الموكل الرئيسي بالاضافة الي باقي الموكلين ان وجد".
- At least one principal is required ("Add one item at least").
- Fields for each principal. All are mandatory on submit:

| Field (EN / AR) | Control |
|---|---|
| Principal Arabic Name / اسم الموكل (باللغة العربية) | Input |
| Principal English Name / اسم الموكل (باللغة الإنجليزية) | Input |
| Email Address / البريد الإلكتروني | Input, prompt "email@address.com" |
| Principal Nationality / جنسية الموكل | country dropdown; "This field is required" |
| Principal address in Arabic / عنوان الموكل (باللغة العربية) | TextArea |
| Principal address in English / عنوان الموكل (باللغة الإنجليزية) | TextArea |

- Uniqueness within the request is by email: "This user is already added, Please add new one with unique e-mail" / "تمت إضافة هذا المستخدم بالفعل ، يرجى إضافة مستخدم جديد ببريد إلكتروني آخر".

### B.6 Tab 7: Products and Services (`ProductDetails`) **[V]**

- Banner: "More than one product/service can be added". At least one item is required.
- Fields:

| Field (EN / AR) | Who fills it | Mandatory |
|---|---|---|
| Product Category / تصنيف المنتج او الخدمة | **employee only** (Lookup `Agency_ProductCategory`); option "Set Category for All Products" | required for the employee to approve. Message: "You cannot approve the request without selecting the category" / "لا يمكنك استكمال الطلب دون اختيار التصنيف" |
| Product Description in Arabic / وصف المنتج او الخدمة (باللغة العربية) | applicant | yes |
| Product Description in English | applicant | yes |
| Product Trade name (in Arabic) / الاسم التجاري للمنتج (باللغة العربية) | applicant | yes |
| Product Trade name (in English) | applicant | yes |

- Duplicate message: "This product is already added, Please add another one".

### B.7 Tab 8: Agency Details (`AgencyDetails`) **[V]**

- Issuance banner: "Note: If the language of the commercial agency contract is in a language other than Arabic, the contract must be translated into Arabic by a certified legal translator in the United Arab Emirates."
- **Activity Area** (منطقة النشاط): multi-select of emirates. Mandatory ("This field is required").
- **Is the original contract in Arabic?** (هل اصل العقد باللغه العربيه؟): Yes/No radio.
- **Is the agency contract attested?** (تم توثيق / تصديق عقد الوكالة؟): mandatory radio with three options:
  - Ministry of Justice / وزارة العدل. Shown only if `CheckEnableMOJIntegration()`. Opens the **MOJ** lookup block.
  - Ministry of Foreign Affairs / وزارة الخارجية. Opens the **MOFAIC** lookup block.
  - "No, Contract is attested at different entity" / "لا، تم توثيق عقد الوكالة من خلال جهة اخرى".

  The whole attestation section is shown only if `CheckShowAttestationBlocks()`, which is a feature flag.
- If the original contract is **not** in Arabic, a second question appears: "Is Contract attested By Ministry of Foreign Affairs?" (Yes/No). Yes opens a MOFAIC lookup for the original-language contract.
- Attachment sections inside this tab are FormTabSections:
  - Arabic contract.
  - `Agency_ContractInOriginalLanaguage`, shown when the original is not Arabic.
  - `Agency_TermOfContract`, which holds the letter from the principal specifying the contract term.
- **Conditional mandatoriness [V].** The contract upload is mandatory only when no integration record was retrieved: `IsContractMandatory = (ArabicContractMOJId = null and ArabicContractMOFAId = null)`. The same rule applies to the original contract with `OriginalContractAttestMOFAId`. These flags drive ConditionKeys `Agency_ContractIsMandatory` (68) and `Agency_OriginalContractIsMandatory` (69).
- Tab validity: activity areas present AND Arabic-contract attachments valid AND (original-contract attachments valid OR original is Arabic) AND term-of-contract attachments valid.

### B.8 Attachments **[V] keys / [DB] rules**

The attachment list for each service comes from configuration tables:

- `OSUSR_T9N_EXTPROCESSDOCUMENTDEF`, with columns `ISREQUIRED`, `FORMTABID`, `FORMSECTIONID`, `ALLOWEDEXTENSIONS`, `MAXFILESIZE` and `MAXNOOFFILES`.
- `OSUSR_T9N_EXTACTIVITYDOCUMENTDEF`, which sets requirements per step.
- `EXTPROCESSDOCUMENTCONDITION`, which holds conditional rules.

Which documents are mandatory for Issuance versus Renewal is therefore **[DB]**. The agency document keys that exist (`MOE_CommonDef_CS.DocumentDefKey`) are:

| Key (Id) | Purpose |
|---|---|
| Agency_ContractInArabic (320) | Agency contract in Arabic |
| Agency_ContractInEnglish (321) | Contract in original language |
| Agency_LetterFromPrincipalSpecifyingContractTerm (387) | Principal letter specifying the contract term |
| Agency_AuthorizedSignature (318) | Authorized signature |
| Agency_AgentID (323) | Agent ID |
| Agency_ConstructionContract (324) | Construction/establishment contract |
| Agency_OwnersSignatureFormOrTheirRepresentative (325) | Owners' signature form |
| Agency_LicenseOwnerSignature (445) | Licence owner signature |
| Agency_Products (326) | Products document |
| Agency_Issuance_OtherDocuments (327) | Other documents |
| Agency_CertifiedLetterProvingTheAmendment (388) | Amendment proof (amendment) |
| Agency_CommercialLicense (319), Agency_AuthorizationMessage (322) | *inactive* |
| Agency_CommercialAgencyRegistrationCertificate (328) | **Output**: registration certificate |
| Agency_TechnicalInspectionResult (444) | Employee inspection result |

Any extra text shown with attachments is not specific to agencies. The string "All attachments must be translated into Arabic … must not exceed one calendar year after being certified by the Ministry of Foreign Affairs" exists only as a referenced platform text.

### B.9 Validation and submission **[V]**

- `ValidateRequest` (form) checks that all tabs are valid. On submit it also requires `IsValidExpiryDateForRenewal`, so the renewal window is enforced on the client. Generic message: "Missing or In-Valid input data" / "يوجد بيانات ناقصة او غير صحيحة".
- On submit the BL action `Agency_Request_SubmitRequest` runs these steps:
  1. Save the draft.
  2. Launch the BPT process for the service.
  3. Call `Request_SubmitDraft`, which assigns the reference number (see C.4).

---

## C. Workflows

Common mechanics **[V]**:

- Every human activity's OnReady callback calls `Task_Create(RequestId, ActivityId)`. Each decision node calls `Task_GetAction(TaskId)` and branches on `ActionId`.
- The task's assignee role, SLA, available actions and resulting request status come from configuration: `OSUSR_T9N_EXTACTIVITYDEF` (columns `SLA`, `APPROACHINGSLA`, `SLARECIEVERROLEID`, `REASSIGNENABLED`, `AUTOCLOSE`/`CLOSEAFTER`) and `OSUSR_T9N_EXTACTIVITYACTIONDEF` (columns `TASKACTIONID`, `REQUESTSTATUSID`, `ISCOMMENTMANDATORY`). **[DB]**
- The process model fixes only the outcomes `Approve`, `Return` and `Reject`. Approve and Return are TaskActions 2 and 4. The id for Reject was not found in the `TaskAction` static entity.
- The "Request Submission" and "Fees Payment" activities are assigned to `RequesterId`. The other human activities have no fixed user and are routed by role through configuration. **[DB]**

TaskAction labels **[V]** (`MOE_CommonDef_CS.TaskAction`): Submit / ارسال, Approve / موافقة, Return / ارجاع (history label "Returned / تم الارجاع"), SkipPayment / تخطي الدفع, SkipPaymentDueToOrganizationExemption / تخطي الدفع بسبب إعفاء المنشأة. **[I]** "Reject" is probably a configured action (ExtActivityActionDef) that maps to a Rejected status.

### C.1 `AgencyIssuanceWF` (Register) **[V]** (`MOE_Agencies_WF`)

```
Start
 → Request Submission            (human, applicant)
 → Employee Approval             (human, employee)            ── Employee Decision
        Return  → Request Submission (applicant corrects)
        Reject  → End (rejected)
        Approve ↓
 → Employee Submission           (human, no decision node; always continues)
 → Manager Approval              (human)                       ── Manager Decision
        Return  → Request Submission
        Reject  → End
        Approve ↓
 → Fees Payment                  (human, applicant pays)
 → Close Request                 (auto) CreateIssuanceRecord(RequestId)
 → Generate Certificate          (auto) GenerateAgencyRegistrationCertificate
 → Send Certificate              (auto) SendCertificateMail(RequestId, DocumentId, RequesterId)
 → Notify Customs                (auto) SendCertificateMailToCustoms(DocumentId, AgencyId, RequestId)
 → End
```

How each step maps to a request status and role. **[I]** The mapping is inferred from the status keys, which are numbered in this order (`MOE_CommonDef_CS.RequestStatusKey`), from the inspection tabs' visibility rules, and from the roles named by the keys:

| Step | Request status key (Id) | Actor |
|---|---|---|
| Employee Approval | Agency_PendingOnDepartmentOfCommercialRegistration (114) | Commercial Registration / Agencies dept. employee |
| Employee Submission | Agency_UnderTechnicalAndLegalExamination (115). **[V]** The Technical and Legal Inspection tabs are editable and mandatory only in this status. | Examiner employee: writes *Technical Inspection Result* and *Legal Inspection Result*, and searches similar agencies |
| Manager Approval | Agency_UnderReviewByTheDepartmentHead (116) | Head of department |
| Fees Payment | Agency_PendingOnPayment (117) | Applicant |
| Closed | Closed (5) / Rejected (20) | n/a |

Technical inspection tool **[V]** (`TechnicalInspection` block). The examiner searches existing agencies by principal name (AR/EN) and product trade name (AR/EN). The results table shows:

- registration number
- status
- agent name
- principal name
- activity area
- product category
- trade name

This search is the only duplicate/conflict check. It is manual; no automatic block was found.

### C.2 `AgencyRenewalWF` (Renew) **[V]**

```
Start
 → Request Submission            (human, applicant)
 → PaymentDecision               Task_IsPaidWF(RequestId, ExtActivityKey=FirstPayment)
        No  → Request Fees Payment (human, applicant) → Employee Approval
        Yes → Employee Approval
 → Employee Approval             (human, employee)            ── Employee Decision
        Return  → Request Submission
        Reject  → End
        Approve ↓
 → Close Request                 (auto) UpdateAgencyForRenew(RequestId)
 → Generate Certificate          (auto) GenerateAgencyRegistrationCertificate (renewal title)
 → Send Certificate              (auto) SendCertificateMail
 → End
```

Differences from issuance **[V]**:

- Renewal is paid **upfront**, before review. Issuance is paid only after the manager approves.
- Renewal has a single employee approval. It has no technical/legal examination and no manager step.
- Renewal does **not** send the certificate to Customs.
- The final status key is **[I]** `Agency_RequestApprovedAndRenewed` (186).

### C.3 What happens on approval **[V]**

**Issuance: `CreateIssuanceRecord`**

1. `EntryNumber = (highest existing Agency.EntryNumber) + 1`. The value comes from aggregate `GetLastAgencyEntryNumber` (sorted descending, max 1 record). It is a plain integer sequence with no prefix and no yearly reset.
2. `IssuanceDate = AgencyRequest.ModifiedDate` (the approval time).
3. `IssuanceExpiryDate = AddYears(AddDays(IssuanceDate, -1), 1)`, so the **validity is 1 year** (for example, 10 Mar 2025 to 9 Mar 2026).
4. `StatusId = Active`, `IsCompleted = True`. Capital, contract flags and the MOJ/MOFA ids are copied from the request.
5. Creates the Agency's ActivityEmirate, Principal and Product rows, and builds search indices from the names (`CreateTextIndex`). Updates OrganizationOwners with `UpdateOwners`.
6. `SaveAgencyHistory` writes the first snapshot.
7. Links the request to the agency (`Request_SetOwnerItemId`).

**Renewal: `UpdateAgencyForRenew`**

- Calls `UpdateAgencyByRequestId(NewStatus=Active, UpdateAllTabs=True, NewExpirationDate=AddYears(<current IssuanceExpiryDate>, 1))`. The new expiry is the **previous expiry + 1 year**, so a late renewal is not extended from the approval date.
- `LatestRenewalDate = now`. The status returns to Active, and admin status-change fields are cleared.
- Sections (owners, products, principals, emirates) are rewritten from the request data. A new `AgencyHistory` snapshot is created.

### C.4 Request reference number **[V]** (`MOE_Common_CS.Generate_Reference_No`)

Format: `MOE-<ServiceCategoryCode>-<ServiceCode>-<7-digit counter>-<yyyyMMdd>`.

- The service category code for agencies is `AG` (`ServiceCategory` Agencies, Id 11, LabelAr الوكالات التجارية).
- The service codes are **[DB]** (`OSUSR_T9N_SERVICE.CODE`).
- The counter is kept per service and resets each year.

### C.5 Notifications **[V] keys / [DB] texts**

Templates are in `OSUSR_T9N_NOTIFICATIONTEMPLATE` (columns `SUBJECT`/`SUBJECTAR`, `BODY`/`BODYAR`, `SMS`). Each template supports email and SMS. **[DB]**

Notifications raised during the request:

- Submission. Platform `Request_SubmitDraft_NotifyApplicant`.
- Task transitions. Platform-handled.
- **Certificate email to the requester.** `SendCertificateMail`, with the PDF attached.
- **Issuance only.** Email to the Customs authority of **each activity emirate**: `SendCertificateMailPerEmirate`, sent to `Custom.CustomsEmail` with the certificate attached. The parameters include the reference number and the service name. Notification key `Agency_CustomsNotice` (167).

Notifications raised by lifecycle timers (section D.4) go to all representatives of the agent entity through `SendNotificationToOrgRepresentatives_ByCategory`:

- `Agency_BeforeExpirationNotice`
- `Agency_ExpiredNotice`
- `Agency_GracePeriodMonthlyNotice`
- `Agency_BeforeCancellationNotice`
- `Agency_SuspendedNotice`
- `Agency_CanceledNotice`

Template parameters include `RegistrationNumber`, `ExpiryDate`, `Days`, `CancelationDate`, `OrganizationNameEn`/`OrganizationNameAr` and `RenewalURLEn`/`RenewalURLAr` (the base URL plus the Renewal service URL).

### C.6 SLAs **[DB]**

The request-level `SLA`/`APPROACHINGSLA` and the activity-level `SLA`/`APPROACHINGSLA`/reminders (`OSUSR_T9N_EXTACTIVITYSLAREMINDERS`) are configuration. No SLA is hard-coded in the agency processes.

---

## D. Business rules

### D.1 Eligibility (who can apply) **[V]** (SQL `GetOrganizations` in `GetOrganizationListRefined`)

The applicant must be a logged-in user who is a non-deleted **representative** (`OrganizationRepresentative.RepresentativeUserId`) of an entity that meets all of these conditions:

- The entity is not deleted.
- Its establishment status is not "Unestablished".
- Its legal form is not one flagged `IsEligableForForiegn`, so foreign-company forms are excluded.
- Its organization category is not "Outside UAE" (`OnlyInsideUAE=True`).

For **renewal**, the entity must also have at least one agency (`OnlyWithIssuance`). The applicant then chooses an agency that is Active or Expired.

The user-facing wording says the applicant must represent a "national entity established within the UAE". **[I]** No check on the nationality of individual owners or on licence activity was found in the agency modules. Being a "national entity" is enforced through legal form and category.

### D.2 Renewal window **[V]**

- **Client** (`ValidateExpiryDateForRenewal`): allowed when `ExpiryDate - 60 days ≤ now ≤ ExpiryDate + 1 year`. The 60 days and 1 year are **hard-coded**.
- The configuration keys `Agency_AllowedRenewalPeriodBeforeExpirationDays` (226) and `Agency_RenewalNotifyPeriodDays` (227) drive the reminder timers only. Their values are **[DB]**.
- After about 1 year of expiry the agency is **Suspended** by the system. After about 2 years it is **Cancelled**. See D.4. **[I]** The year counts come from code comments; the actual values are config.

### D.3 Fees and fines **[V] codes / [DB] amounts**

Payment lines come from `GetAgencyPaymentVariables`. Amounts are in `OSUSR_T9N_PAYMENTSERVICECODES` (`AMOUNT`, `EDIRHAMCODE`, `ISMANDATORY`). **[DB]**

| Service | Payment code (Id) | Label (from static entity) | Rule |
|---|---|---|---|
| Issuance | Agency_IssuanceFee (104) | "Registering commercial agency in the record of commercial agents fees" | always, quantity 1 |
| Renewal | Agency_Renewal (124) | "Renewal of commercial agency registration in the commercial agents register" | always, quantity 1 |
| Renewal | Agency_Renewal_Penalty (125) | "Delay in renewing the registration of a commercial agency for more than (15) days from the date of expiration…" | if `CheckIfRenewalHasPenalty`: submitted on/after **2024-10-10** AND `SubmissionDate - IssuanceExpiryDate > AgenciesGraceDays` (site property, **default 15**). Quantity 1, so a flat fine. |
| Renewal + amendment | Agency_Amendment_Penalty (114) | "Delay for notation to modify the commercial agents record data for more than (60) days from the date of the amendment" | only when `EnableUpdate` and `CheckIfAmendmentHasPenalty`; parameter = `OldestModificationDate + 1 month` |

Payment may be skipped for exempt entities: `Organization.ISEXEMPTED` together with TaskAction `SkipPaymentDueToOrganizationExemption`. **[I]** This is a platform behaviour and was not seen in the agency processes.

### D.4 Lifecycle timers (daily, 00:00) **[V]** (`MOE_Agencies_WF` timers → `MOE_Agencies_CS` actions)

| Timer action | Selection | Effect |
|---|---|---|
| NotifyAgentciesAboutToBeExpired | Active, expiry = today + `Agency_AllowedRenewalPeriodBeforeExpirationDays` | notify `Agency_BeforeExpirationNotice` |
| MarkAgenciesAsExpired | Active, expiry < today | status → **Expired**, history snapshot, regenerate certificate, notify `Agency_ExpiredNotice` |
| NotifyAllExpiredAgencies_Remaining12 (6 timers: N = 12, 9, 6, 3, 2, 1) | Active or Expired, expiry = today − (15 − N) days | notify `Agency_ExpiredNotice` with "Days" = N (countdown to the 15-day penalty) |
| NotifyAgentciesGracePeriod | Active, expiry in a list of future dates stepped by `Agency_RenewalNotifyPeriodDays` | notify `Agency_GracePeriodMonthlyNotice` (incl. CancelationDate = expiry + 1 year) |
| NotifyAgentciesAboutToBeCanceled | Expired, expiry = (today + `Agency_AllowedRenewalPeriodBeforeCancellationMonth` months) − `Agency_RenewalGracePeriodYears` | notify `Agency_BeforeCancellationNotice` |
| StopExpiredAgenciesAfterGracePeriod | not Cancelled/Revoked, expiry < today − `Agency_RenewalGracePeriodAfterSuspensionYears` | status → **Suspended** ("Agency stop by the system - تم الايقاف عن طريق النظام"), cancel in-progress requests, certificate, notify `Agency_SuspendedNotice` |
| CancelExpiredAgenciesAfterGracePeriod | not Cancelled/Revoked, expiry < today − `Agency_RenewalGracePeriodYears` | status → **Cancelled** ("Agency canceled by the system - تم الإلغاء عن طريق النظام"), cancellation notice certificate, cancel in-progress requests, notify `Agency_CanceledNotice` |

### D.5 Other rules **[V]**

- An incomplete agency (`Agency.IsCompleted = false`, from migration) cannot be renewed alone. The applicant must file an Amendment, or a renewal with amendment if `EnableUpdate` is set.
- Within one request, principals must have unique emails, and products and owners must not repeat.
- The employee must assign a product category to every product before approving.
- Integrations used:
  - **NER**: National Economic Register, licence data and owners.
  - **MOJ**: notarised contract lookup (`MOE_MOJ_Integration.MOJ`).
  - **MOFAIC**: attested contract lookup (`MOE_MOFAIC_Integrations.MOFAData`).
  - **Payment gateway**: platform payment with e-Dirham codes.
  - **Customs**: email per emirate.
  - **UAE PASS**: login, platform.

### D.6 Issuance and renewal compared

| Aspect | Issuance | Renewal |
|---|---|---|
| Data entry | full form | select existing registration; data read-only (prefilled from latest history) |
| Agencies selectable | n/a | Active or Expired of the chosen entity |
| Window | n/a | −60 days … +1 year around expiry |
| Payment timing | after head-of-department approval | at submission (before review) |
| Review steps | employee → examiner (technical + legal) → head | employee only |
| Fees | IssuanceFee | Renewal (+ Renewal_Penalty after 15 days; + Amendment_Penalty if combined amendment) |
| On approval | new Agency, EntryNumber = max+1, validity 1 year | expiry = old expiry + 1 year, status Active, LatestRenewalDate |
| Certificate title | "Commercial agency registration certificate / شهادة قيد وكالة تجارية" | "Commercial agency registration renewal certificate / شهادة تجديد قيد وكالة تجارية" |
| Customs notification | yes, per activity emirate | no |

---

## E. Certificate (output)

Generated by `GenerateAgencyRegistrationCertificate` (`MOE_Agencies_CS`) with the platform `GenerateCertificate` and CertificateDefKey `Agency_IssuanceCertificate` (319). The HTML template is in `OSUSR_T9N_CERTIFICATEDEF.TEMPLATECONTENT`. **[DB]** The output document is DocumentDefKey `Agency_CommercialAgencyRegistrationCertificate` (328).

Template parameters passed **[V]**:

| Parameter | Value |
|---|---|
| TitleEn / TitleAr | Issuance: "Commercial agency registration certificate" / "شهادة قيد وكالة تجارية". Renewal: "Commercial agency registration renewal certificate" / "شهادة تجديد قيد وكالة تجارية". |
| IntroEn / IntroAr | "the agency was registered with the below information:" / "تم قيد الوكالة بالبيانات التالية:" |
| Agency_AgentName / Agency_AgentNameAr | agent entity name EN/AR |
| LegalForm / LegalFormAr | agent legal form |
| RegistrationNumber | EntryNumber |
| RegistrationDate | IssuanceDate (dd-MM-yyyy) |
| RegistrationExpiryDate | expiry (dd-MM-yyyy); blank if Cancelled/Revoked/Suspended |
| IssueDate | today |
| ActivityLocation / ActivityLocationAr | emirates joined with " - ", or "The United Arab Emirates / الإمارات العربية المتحدة" if all |
| Agency_PrincipalList | list of PrincipalName / PrincipalNameAr |
| Agency_ProductList | list of ProductCategoryName(=DescriptionEn) / …Ar, TradeName / TradeNameAr (fallback "It was not added / لم يتم إضافتها") |
| Status / StatusAr | AgencyStatus label |
| CancellationNotes, CancellationReason, HideNotes, HideCancellationNotes | used when the same template renders a cancellation notice |
| CertificateName / CertificateNameAr | document definition name |

Other certificate facts:

- The certificate is searchable by `EntryNumber` (`SearchableIdentifiers`) and linked to the agency (`OwnerItemId`).
- The platform `Certificate` table stores a `REFERENCENUMBER` and a `VERIFICATIONNUMBER`. **[I]** These are used for QR/verification.
- The file name is `<doc name EN> <doc name AR>.pdf`.
- The certificate's validity equals the registration validity (1 year).
- The certificate is regenerated whenever the status changes (expiry, suspension, cancellation).
- Before approving, an employee can download a temporary certificate ("Download updated certificate to review", `GenerateTempCertificate`).

---

## Open questions / unclear

1. **The agency DB tables are missing from `eservices_schema.sql`.** We need the schema of the catalog that holds `MOE_Agencies_CS` (column sizes, real nullability, indexes), or confirmation that the OML is the reference.
2. Configuration data is not in the export:
   - fee amounts
   - attachment list and mandatory flags per service and step
   - roles per step
   - SLAs
   - notification texts
   - the values of `Agency_*` configuration keys (renewal notify days, grace years)
   - service codes
   - product category names (`Agency_ProductCategory_Category1..5`)

   A data export of the `OSUSR_T9N_*` tables is needed.
3. The 60-day / 1-year renewal window is hard-coded in the UI, while the timers use configuration keys. Which one is authoritative?
4. The Stop (suspend) and Cancel timers use the same status filter. Is a suspended agency meant to be cancelled automatically after the second grace period?
5. "Renewal is not allowed, kindly contact the agency department" (`NotAllowedRenewalMessage`): the trigger condition was not found.
6. There is no agency type (exclusive, distributor, etc.) and there are no contract dates in the model. Confirm with the business whether the new platform should capture them; the law and the old paper form may require them.
7. Eligibility only requires a "national entity inside UAE" through legal form and category. Confirm whether rules such as 51% UAE-national ownership or a specific licence activity must be enforced.
8. The "Employee Submission" step in issuance has no decision branch. Confirm that it is the technical/legal examination step and whether the examiner can return or reject.
9. Renewal with amendment (`EnableUpdate`, RenewalType 3) is marked inactive. Confirm whether it should exist.

## Key source elements relied on

- `MOE_Agencies_CS`:
  - Entities: `Agency`, `AgencyHistory`, `AgencyRequest`, `Principal*`, `Product*`, `ActivityEmirate*`, `OrganizationOwner*`, `SaveRights`.
  - Static entities: `AgencyStatus`, `AgencyRenewalType`, `AgencyUpdatingInfoType`, `RegistrationExpiryDateFilters`.
  - Site property: `AgenciesGraceDays` (=15).
  - Actions: `CreateIssuanceRecord`, `UpdateAgencyForRenew`, `UpdateAgencyByRequestId`, `SaveAgencyHistory`, `GetAgencyPaymentVariables`, `CheckIfRenewalHasPenalty`, `GenerateAgencyRegistrationCertificate`, `GenerateAgencyCertificate`, `SerializePrincipals`, `SerializeProducts`, `SendCertificateMailToCustoms`, `SendCertificateMailPerEmirate`, `GetOrganizationListRefined` (SQL `GetOrganizations`), `CheckAgencyHasInProgressMoveRequest`, `MarkAgenciesAsExpired`, `Notify*`, `StopExpiredAgenciesAfterGracePeriod`, `CancelExpiredAgenciesAfterGracePeriod`, `NotifyAllExpiredAgencies_Remaining12`.
- `MOE_Agencies_WF`: processes `AgencyIssuanceWF` and `AgencyRenewalWF`, and the 12 timers.
- `MOE_Agencies_BL`: `Agency_Request_SubmitRequest`.
- `MOE_Agencies_CW`:
  - Blocks: `AgencyRequest`, `AgencyRequestForm`, `AgencyDetails`, `PrincipalDetails`, `ProductDetails`, `AgentAdditionalDetails`, `TradeLicenseData`, `AgencyRegistrationDetails`, `TechnicalInspection`, `LegalInspection`.
  - Client actions: `ValidateRequest`, `ValidateExpiryDateForRenewal`, `GetAgencyDetailsById`, `GetOrgInfo`, `GetOrgList`, `ArContact_RadioGroupOnChange`, `MOJ_FetchArContractData`, `MOFA_Fetch*`.
- `Agencies`: screens `Issuance` and `Renewal`.
- `MOE_CommonDef_CS` static entities: `ServiceKey`, `RequestStatusKey`, `RequestStatusCategory`, `DocumentDefKey`, `LookupType`, `LookupKey`, `ConditionKey`, `PaymentCodeKeys`, `NotificationKey`, `ConfigurationKey`, `CertificateDefKey`, `TaskAction`, `FormTab`, `FormTabSection`, `ServiceCategory`.
- `MOE_Common_CS`: `Request_SubmitDraft`, `Generate_Reference_No`.
- `eservices_schema.sql`: `OSUSR_T9N_EXTPROCESSDEF`, `EXTACTIVITYDEF`, `EXTACTIVITYACTIONDEF`, `EXTPROCESSDOCUMENTDEF`, `EXTACTIVITYDOCUMENTDEF`, `EXTACTIVITYPAYMENTDEF`, `PAYMENTSERVICECODES`, `LOOKUP`, `LOOKUPTYPE`, `SERVICE`, `REQUESTSTATUS`, `NOTIFICATIONTEMPLATE`, `CONFIGURATION`, `CERTIFICATEDEF`, `OSUSR_IM3_REQUEST`, `TASK`, `ORGANIZATION`, `ORGANIZATIONLEGALFORMS`, `ORGANIZATIONREPRESENTATIVE`, `CERTIFICATE`.

No personal or sample data from the source is reproduced in this report.
