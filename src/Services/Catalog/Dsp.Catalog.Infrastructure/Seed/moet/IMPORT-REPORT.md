# MoET service catalogue import

Source: https://www.moet.gov.ae/en/services and https://www.moet.gov.ae/ar/services, plus every linked service page in both languages (fetched 2026-12-01).

## How the data was collected

- The listing and service pages are server-rendered by Liferay. There is no `__NEXT_DATA__` or public JSON API, so the HTML was fetched over plain HTTP and parsed.
- The listing groups services into accordion categories. Categories are imported as topics. Some services sit in dropdowns (for example "Auditor Register" with Individuals, National companies and Foreign branches); each dropdown option links to its own service page, so each option is imported as its own service.
- English and Arabic pages are paired through the English page's `hreflang="ar-SA"` alternate link. Arabic slugs on the site are percent-encoded Arabic, so the English slug is used.
- `application` is always `{"mode":"external"}` and uses the service page's **Start Service** link.

## Counts

| | |
|---|---|
| Topics | 13 |
| Services | 117 |
| With fees `none` / `fixed` / `from` / no fees field | 36 / 51 / 28 / 2 |
| With detailed fee groups | 66 |
| With processingTime | 110 |
| With documents / steps / requirements | 114 / 115 / 115 |
| With SDGs | 90 |

## Validation

Checked with a validation script (`validate.py`, kept in the session scratchpad and not added to the repo). It checks required fields, the code and slug patterns, that codes and slugs are unique, that every topic exists, that `externalUrl` is absolute, the fee rules, the enum values, that document codes are present and unique, and that every localised text has both languages.

```
topics: 13  services: 117  errors: 0  warnings: 2
WARN apply-for-job.json: empty summary
WARN request-for-registering-a-license.json: English text at /steps/0/text contains Arabic (as on the site)
```

## Topics

| Order | Slug | English | Arabic | Services |
|---|---|---|---|---|
| 1 | `consumer-protection` | Consumer Protection and Commercial Control | حماية المستهلك والرقابة التجارية | 4 |
| 2 | `private-joint-stock-companies` | Private Joint Stock Companies | الشركات المساهمة الخاصة | 9 |
| 3 | `commercial-agencies` | Commercial Agencies | الوكالات التجارية | 9 |
| 4 | `auditing-accounts` | Auditing Accounts | مدققي الحسابات | 20 |
| 5 | `industrial-property` | Industrial Property | الملكية الصناعية | 18 |
| 6 | `foreign-company-branches` | Branches Of Foreign Company | فروع الشركات الأجنبية | 9 |
| 7 | `smes` | The National Programme for Small and Medium Enterprises | المشاريع الصغيرة و المتوسطة | 1 |
| 8 | `intellectual-works` | Intellectual Works | المصنفات الفكرية | 6 |
| 9 | `customer-service` | Customer Service | خدمة المتعاملين | 1 |
| 10 | `competition` | Competition Services | خدمات المنافسة | 1 |
| 11 | `trademarks` | Trademark | العلامات التجارية | 37 |
| 12 | `anti-money-laundering` | Anti Money Laundering | مواجهه غسل الأموال | 1 |
| 13 | `human-resources` | Human Resources | الموارد البشرية | 1 |

## Fields not on the site, or derived

- **Not shown on any service page, left empty:** `outputs`, `legalBasis`, `faqs` and `termsAndConditions`. `relatedServices` is empty because the "Related Services" block on every page has no links. `isMostRequested` is `false` because the site does not mark any service as most requested.
- **`summary` and `description`:** each page has a single intro paragraph under the title. It is used for both fields.
- **`audiences`:** worked out from the page's "Target Audience" text (for example "Companies, establishments and individuals" becomes individuals and businesses). The original wording is kept in `eligibleApplicants`.
- **`processingTime`:** parsed from "Average Duration for Service Delivery". "Immediate" and "Instant" become `instant`, and "One working day" becomes 1 `workingDays`. The original wording is always kept in `note`. Where the duration is given in months, `unit` is `days` with no `value`, and the months are only in the note.
- **`fees.summary`:** "N/A" or "No fees" becomes `none`. A single amount becomes `fixed`. Several amounts become `from` the lowest amount, unless the page states a total, which is then `fixed`. Two summaries were set by hand from the page text: Registration of Private Joint Stock Company is fixed at 15,000 (the page says "Service fee: AED 15,000") and Merge (or acquisition) foreign Entity is from 7,500. Fee lines become `groups[0].items` only when the English and Arabic lines pair one to one by amount. Lines about fines, penalties or late payment become `fines`.
- **`channels`:** "MoET website" becomes `website` and "MoET smart app" becomes `smartApp`. **`contact`** is the phone number and email shown on each page.
- **`documentGroups`:** there is one group per service, "Required Documents". Document `code` is the English name in upper case, cut to about 40 characters at a word boundary. `mandatory` is `true` unless the English text says "optional", "if any" or "if applicable". The site never marks documents as mandatory or optional.
- **`steps.actor`:** taken from the site's step markers. Customer steps become `applicant` and MoET steps become `entity`.
- **`application.requiresLogin`:** the site does not state this. It is set to `true` for every eServices link, and `false` only where the start link is a public page (Registered IP Agents List, IP Digital Library, National Programme page).
- **`searchKeywords`:** the topic name in English and Arabic, plus the dropdown group name where there is one. **`icon`:** chosen per topic from the allowed list.
- **`code`:** none of the services shows an official code, so `code` is the slug in upper case, cut to 50 characters.

## Services not imported

The listing HTML also contains 8 categories marked with the CSS class `hide`, so visitors never see them: "Auditing Accounts - old" (20 entries), "Trademark - Beta Version" (26 entries), "Foreign Company Services" (9 entries), "Competition and Consumer Protection Services" (2 entries), "Cooperative Society Services" (2 entries), "Patents and Industrial Design Services" (20 entries), "Private Joint Stock Companies Services" (5 entries), "Commercial Agencies’ Services - old version" (9 entries). Most are older versions of the visible categories, such as "Auditing Accounts - old", "Commercial Agencies’ Services - old version" and "Trademark - Beta Version". They are not part of the public catalogue and were not imported.

Every visible service was imported. "Apply For Job" (Human Resources) has no service page; the listing only links to the external jobs portal. It was imported with only its name, topic, external URL and phone number, and an empty summary.

## Per-service notes (gaps, merges, estimates)

Where the English and Arabic pages list a different number of items in a section, both lists were kept in full as one bilingual entry, with lines separated by `\n`. They were not split, because splitting would mean guessing which lines match.

- **price-increase-request-1**
  - requirements: en has 45 items, ar has 50; merged into a single bilingual entry
- **consumer-protection-and-commercial-control-violation-fine-payments**
  - fees: en/ar fine/penalty notes could not be paired (1 vs 0); fines omitted
- **registration-of-private-joint-stock-company-1**
  - fees: summary set by reviewer from the page text (fixed 15000 AED)
  - documents: en lists 18 documents, ar lists 19; kept as one combined bilingual entry
- **general-assembly-of-private-joint-stock-company**
  - documents: en lists 6 documents, ar lists 8; kept as one combined bilingual entry
- **data-entry-of-registered-private-joint-stock-company**
  - documents: en lists 6 documents, ar lists 7; kept as one combined bilingual entry
- **inquiry-of-registered-private-joint-stock-company**
  - steps: actor markers differ between en/ar pages; English markers used
- **register-commercial-agency**
  - steps: actor markers differ between en/ar pages; English markers used
- **commercial-agency-inquiry**
  - fees: en/ar fee lines could not be paired 1:1 (1 en vs 2 ar amount lines); detailed fee groups omitted, summary from English
- **request-to-register-natural-persons-in-the-practicing-auditors-register**
  - fees: several amounts listed; summary = "from" lowest amount (100 AED)
- **request-to-register-national-auditing-companies-in-the-auditors-register**
  - fees: several amounts listed; summary = "from" lowest amount (100 AED)
- **request-to-register-foreign-auditing-companies-branches-in-the-auditors-register**
  - fees: several amounts listed; summary = "from" lowest amount (100 AED)
  - requirements: en has 1 items, ar has 2; merged into a single bilingual entry
  - documents: en lists 1 documents, ar lists 5; kept as one combined bilingual entry
- **request-to-register-branches-of-national-auditing-companies-in-the-auditors-register-1**
  - fees: several amounts listed; summary = "from" lowest amount (100 AED)
  - fees: en/ar fee lines could not be paired 1:1 (3 en vs 2 ar amount lines); detailed fee groups omitted, summary from English
  - requirements: en has 2 items, ar has 3; merged into a single bilingual entry
- **request-to-add-branches-of-foreign-auditing-companies-in-the-auditors-register**
  - fees: several amounts listed; summary = "from" lowest amount (100 AED)
  - documents: en lists 9 documents, ar lists 5; kept as one combined bilingual entry
  - steps: actor markers differ between en/ar pages; English markers used
- **request-to-renew-the-registration-of-natural-persons-in-the-auditors-register**
  - fees: several amounts listed; summary = "from" lowest amount (100 AED)
- **request-to-renew-the-registration-of-natural-persons-in-the-auditors-register-for-non-practitioner**
  - code: upper-cased slug truncated to 50 chars collides with another service; suffix -2 added
  - fees: several amounts listed; summary = "from" lowest amount (100 AED)
- **request-to-renew-branches-of-foreign-auditing-companies-in-the-auditors-register**
  - steps: actor markers differ between en/ar pages; English markers used
- **request-to-cancel-the-registration-of-national-auditing-companies-in-the-auditors-register**
  - steps: actor markers differ between en/ar pages; English markers used
- **registering-a-patent**
  - slug: site URL slug "renew-registration-of-industrial-property-agent-2" belongs to a different service name; slug derived from the English name instead
  - processingTime: duration expressed in months ("(2) months from the date of submitting the application until the completion of the legal examination if all the submitted documents were correct
(18) months from the date of paying examination fees until the date of receiving the examination results
(2) months from the date of paying registration fees until the publication of the patent"); unit "days" with no value, wording kept in note
  - fees: several amounts listed; summary = "from" lowest amount (400 AED)
  - fees: en/ar fee lines could not be paired 1:1 (18 en vs 18 ar amount lines); detailed fee groups omitted, summary from English
  - requirements: en has 7 items, ar has 11; merged into a single bilingual entry
  - documents: en lists 20 documents, ar lists 21; kept as one combined bilingual entry
- **registering-a-utility-model**
  - slug: site URL slug "agent-waiting-shutdown-request" belongs to a different service name; slug derived from the English name instead
  - processingTime: duration expressed in months ("(2) months from the date of submitting the application until the completion of the legal examination if all the submitted documents were correct
(18) months from the date of paying examination fees until the date of receiving the examination results
(2) months from the date of paying registration fees until the publication of the patent"); unit "days" with no value, wording kept in note
  - fees: several amounts listed; summary = "from" lowest amount (100 AED)
  - documents: en lists 24 documents, ar lists 23; kept as one combined bilingual entry
- **registering-an-industrial-design**
  - slug: site URL slug "agent-qualification-test-order" belongs to a different service name; slug derived from the English name instead
  - processingTime: duration expressed in months ("6 months from the date of submitting the application until the completion of the examination if all the submitted documents were correct and all requirments are met
2 months from the date of paying registration fees until the publication of the design"); unit "days" with no value, wording kept in note
  - fees: several amounts listed; summary = "from" lowest amount (100 AED)
  - documents: en lists 19 documents, ar lists 5; kept as one combined bilingual entry
- **request-for-registering-an-integrated-circuit-layout**
  - processingTime: duration expressed in months ("6 months for substantive Examination"); unit "days" with no value, wording kept in note
  - fees: several amounts listed; summary = "from" lowest amount (100 AED)
- **apply-for-linking-industrial-property-user-to-a-patent-application**
  - serviceType: not shown on the page
- **request-for-paying-annuity-fee**
  - fees: several amounts listed; summary = "from" lowest amount (100 AED)
- **request-for-submitting-a-third-party-observation**
  - processingTime: not given on the page (empty or "N/A")
- **request-for-post-grant-re-examination-in-full**
  - processingTime: duration expressed in months ("7 months from the service request date"); unit "days" with no value, wording kept in note
  - fees: several amounts listed; summary = "from" lowest amount (2500 AED)
- **request-for-post-grant-re-examination-in-part**
  - processingTime: duration expressed in months ("7 months from the service request date"); unit "days" with no value, wording kept in note
  - fees: several amounts listed; summary = "from" lowest amount (2500 AED)
- **request-for-registering-a-license**
  - fees: several amounts listed; summary = "from" lowest amount (200 AED)
- **request-for-terminating-a-license**
  - fees: several amounts listed; summary = "from" lowest amount (100 AED)
- **request-for-registering-a-pledge**
  - fees: several amounts listed; summary = "from" lowest amount (200 AED)
- **request-for-terminating-a-pledge**
  - fees: several amounts listed; summary = "from" lowest amount (100 AED)
  - fees: en/ar fee lines could not be paired 1:1 (2 en vs 2 ar amount lines); detailed fee groups omitted, summary from English
- **apply-for-agent-registration-2**
  - processingTime: duration expressed in months ("2 months"); unit "days" with no value, wording kept in note
  - fees: several amounts listed; summary = "from" lowest amount (2000 AED)
- **registered-industrial-property-agents-list**
  - processingTime: duration expressed in months ("1 month"); unit "days" with no value, wording kept in note
- **request-for-designating-an-ip-agent**
  - serviceType: not shown on the page
- **industrial-property-digital-library-2**
  - audiences/eligibleApplicants: no target audience on the page
  - serviceType: not shown on the page
  - processingTime: not given on the page (empty or "N/A")
  - fees: fee section empty on site; fees omitted
  - steps: none on the page
- **register-branch-of-foreign-establishment-1**
  - fees: several amounts listed; summary = "from" lowest amount (3500 AED)
- **foreign-company-branch-renewal**
  - fees: en/ar fee lines could not be paired 1:1 (1 en vs 2 ar amount lines); detailed fee groups omitted, summary from English
  - fees: en/ar fine/penalty notes could not be paired (2 vs 1); fines omitted
  - documents: en lists 1 documents, ar lists 2; kept as one combined bilingual entry
- **foreign-company-branch-registration-freeze**
  - steps: actor markers differ between en/ar pages; English markers used
- **request-to-merge-or-acquisition-foreign-companies**
  - fees: summary set by reviewer from the page text (from 7500 AED)
  - steps: actor markers differ between en/ar pages; English markers used
- **register-compilations**
  - fees: several amounts listed; summary = "from" lowest amount (50 AED)
  - fees: en/ar fee lines could not be paired 1:1 (2 en vs 0 ar amount lines); detailed fee groups omitted, summary from English
- **licensing-registration**
  - fees: several amounts listed; summary = "from" lowest amount (750 AED)
- **copyright-infringement**
  - fees: several amounts listed; summary = "from" lowest amount (100 AED)
  - fees: en/ar fee lines could not be paired 1:1 (2 en vs 0 ar amount lines); detailed fee groups omitted, summary from English
- **register-trademark**
  - fees: several amounts listed; summary = "from" lowest amount (750 AED)
  - documents: en lists 18 documents, ar lists 10; kept as one combined bilingual entry
- **trademark-product-modification**
  - fees: en/ar fee lines could not be paired 1:1 (3 en vs 2 ar amount lines); detailed fee groups omitted, summary from English
  - requirements: en has 1 items, ar has 2; merged into a single bilingual entry
  - documents: en lists 4 documents, ar lists 2; kept as one combined bilingual entry
- **trademark-logo-modification-2**
  - fees: en/ar fee lines could not be paired 1:1 (3 en vs 2 ar amount lines); detailed fee groups omitted, summary from English
- **amend-trademark-owner-information-1**
  - fees: en/ar fee lines could not be paired 1:1 (3 en vs 2 ar amount lines); detailed fee groups omitted, summary from English
- **renew-registration-of-trademark**
  - fees: several amounts listed; summary = "from" lowest amount (750 AED)
- **trademark-inquiry-for-government-1**
  - audiences: "government" added because the service name targets government entities
- **transfer-trademark**
  - fees: several amounts listed; summary = "from" lowest amount (750 AED)
- **change-trademark-agent**
  - fees: en/ar fee lines could not be paired 1:1 (3 en vs 2 ar amount lines); detailed fee groups omitted, summary from English
- **submit-a-power-of-attorney**
  - processingTime: not given on the page (empty or "N/A")
- **submit-a-priority-document**
  - processingTime: not given on the page (empty or "N/A")
- **licence-use-of-trademark**
  - steps: actor markers differ between en/ar pages; English markers used
- **license-usage-of-internal-trademark**
  - steps: actor markers differ between en/ar pages; English markers used
- **trademark-license-cancellation**
  - fees: en/ar fee lines could not be paired 1:1 (3 en vs 2 ar amount lines); detailed fee groups omitted, summary from English
- **trademark-agent-registration**
  - steps: actor markers differ between en/ar pages; English markers used
- **trademark-agent-registration-renewal**
  - documents: en lists 2 documents, ar lists 1; kept as one combined bilingual entry
- **grievance-request-against-the-department-s-decision-regarding-a-trademark**
  - fees: several amounts listed; summary = "from" lowest amount (1850 AED)
  - fees: en/ar fee lines could not be paired 1:1 (3 en vs 5 ar amount lines); detailed fee groups omitted, summary from English
  - documents: en lists 3 documents, ar lists 2; kept as one combined bilingual entry
- **request-a-hearing-regarding-a-trademark-objector**
  - processingTime: not given on the page (empty or "N/A")
  - documents: only the English page lists required documents (N/A); omitted because the other language has none
- **request-a-hearing-regarding-a-trademark-objectee**
  - processingTime: not given on the page (empty or "N/A")
- **aml-fines-payments-1**
  - documents: en lists 2 documents, ar lists 1; kept as one combined bilingual entry
- **apply-for-job**
  - no service detail page on the site (listing entry only links to the external jobs portal); only name, topic, external URL and the listing phone number (800-1222) imported; summary left empty

## Imported services

| # | Slug | Code | English name | Arabic name | Topic | Fees | Source (en) |
|---|---|---|---|---|---|---|---|
| 1 | `request-to-recall-goods` | `REQUEST-TO-RECALL-GOODS` | Request to recall goods | طلب استدعاء السلع الغير مطابقة للمواصفات | consumer-protection | none | https://www.moet.gov.ae/en/w/request-to-recall-goods |
| 2 | `price-increase-request-1` | `PRICE-INCREASE-REQUEST-1` | Apply for Price Increase Requests | التقديم على طلبات رفع الأسعار | consumer-protection | none | https://www.moet.gov.ae/en/w/price-increase-request-1 |
| 3 | `consumer-complaints-2` | `CONSUMER-COMPLAINTS-2` | Resolve Consumers Complaints | حل شكاوى المستهلكين | consumer-protection | none | https://www.moet.gov.ae/en/w/consumer-complaints-2 |
| 4 | `consumer-protection-and-commercial-control-violation-fine-payments` | `CONSUMER-PROTECTION-AND-COMMERCIAL-CONTROL-VIOLATI` | Consumer protection and commercial control Violation Fine Payments | دفع مخالفات حماية المستهلك والرقابة التجارية | consumer-protection | none | https://www.moet.gov.ae/en/w/consumer-protection-and-commercial-control-violation-fine-payments |
| 5 | `registration-of-private-joint-stock-company-1` | `REGISTRATION-OF-PRIVATE-JOINT-STOCK-COMPANY-1` | Registration of Private Joint Stock Company | قيد الشركات المساهمة الخاصة | private-joint-stock-companies | fixed 15,000 AED | https://www.moet.gov.ae/en/w/registration-of-private-joint-stock-company-1 |
| 6 | `general-assembly-of-private-joint-stock-company` | `GENERAL-ASSEMBLY-OF-PRIVATE-JOINT-STOCK-COMPANY` | General Assembly of Private Joint Stock Company | طلب عقد إجتماع الجمعية العمومية للشركات المساهمة الخاصة | private-joint-stock-companies | none | https://www.moet.gov.ae/en/w/general-assembly-of-private-joint-stock-company |
| 7 | `modification-of-private-joint-stock-company` | `MODIFICATION-OF-PRIVATE-JOINT-STOCK-COMPANY` | Amend Registration of Private Joint Stock Companies | تعديل قيد الشركات المساهمة الخاصة | private-joint-stock-companies | none | https://www.moet.gov.ae/en/w/modification-of-private-joint-stock-company |
| 8 | `renewal-of-private-joint-stock-company-registration-1` | `RENEWAL-OF-PRIVATE-JOINT-STOCK-COMPANY-REGISTRATIO` | Renewal of Private Joint Stock Company Registration | تجديد قيد الشركات المساهمة الخاصة | private-joint-stock-companies | none | https://www.moet.gov.ae/en/w/renewal-of-private-joint-stock-company-registration-1 |
| 9 | `cancellation-of-private-joint-stock-company` | `CANCELLATION-OF-PRIVATE-JOINT-STOCK-COMPANY` | Cancellation of Private Joint Stock Company | إلغاء قيد الشركات المساهمة الخاصة | private-joint-stock-companies | none | https://www.moet.gov.ae/en/w/cancellation-of-private-joint-stock-company |
| 10 | `true-copy-of-private-joint-stock-company-documents` | `TRUE-COPY-OF-PRIVATE-JOINT-STOCK-COMPANY-DOCUMENTS` | True Copy of Private Joint Stock Company Documents | نسخة طبق الأصل من مستندات الشركات المساهمة الخاصة | private-joint-stock-companies | fixed 50 AED | https://www.moet.gov.ae/en/w/true-copy-of-private-joint-stock-company-documents |
| 11 | `data-entry-of-registered-private-joint-stock-company` | `DATA-ENTRY-OF-REGISTERED-PRIVATE-JOINT-STOCK-COMPA` | Data Entry of Registered Private Joint Stock Company | ادخال بيانات قيد شركة مساهمة خاصة مسجلة لدى الوزارة | private-joint-stock-companies | none | https://www.moet.gov.ae/en/w/data-entry-of-registered-private-joint-stock-company |
| 12 | `to-whom-it-may-concern-certificate-of-private-joint-stock-company` | `TO-WHOM-IT-MAY-CONCERN-CERTIFICATE-OF-PRIVATE-JOIN` | To Whom It May Concern Certificate of Private Joint Stock Company | شهادة لمن يهمه الأمر للشركات المساهمة الخاصة | private-joint-stock-companies | fixed 50 AED | https://www.moet.gov.ae/en/w/to-whom-it-may-concern-certificate-of-private-joint-stock-company |
| 13 | `inquiry-of-registered-private-joint-stock-company` | `INQUIRY-OF-REGISTERED-PRIVATE-JOINT-STOCK-COMPANY` | Inquiry of Registered Private Joint Stock Company | الإستعلام عن قيد الشركات المساهمة الخاصة | private-joint-stock-companies | none | https://www.moet.gov.ae/en/w/inquiry-of-registered-private-joint-stock-company |
| 14 | `register-commercial-agency` | `REGISTER-COMMERCIAL-AGENCY` | Register Commercial Agency | قيد وكالة تجارية | commercial-agencies | fixed 7,500 AED | https://www.moet.gov.ae/en/w/register-commercial-agency |
| 15 | `amend-registration-of-commercial-agency` | `AMEND-REGISTRATION-OF-COMMERCIAL-AGENCY` | Amend Registration of Commercial Agency | تعديل قيد وكالة تجارية | commercial-agencies | none | https://www.moet.gov.ae/en/w/amend-registration-of-commercial-agency |
| 16 | `renew-registration-of-commercial-agency-1` | `RENEW-REGISTRATION-OF-COMMERCIAL-AGENCY-1` | Renew Registration of Commercial Agency | تجديد قيد وكالة تجارية | commercial-agencies | fixed 3,000 AED | https://www.moet.gov.ae/en/w/renew-registration-of-commercial-agency-1 |
| 17 | `transfer-agency-1` | `TRANSFER-AGENCY-1` | Transfer Agency | نقل وكالة تجارية | commercial-agencies | none | https://www.moet.gov.ae/en/w/transfer-agency-1 |
| 18 | `deregister-commercial-agency-1` | `DEREGISTER-COMMERCIAL-AGENCY-1` | Deregister Commercial Agency | إلغاء قيد وكالة تجارية | commercial-agencies | none | https://www.moet.gov.ae/en/w/deregister-commercial-agency-1 |
| 19 | `request-for-the-inspection-of-transgress-on-commercial-agency-1` | `REQUEST-FOR-THE-INSPECTION-OF-TRANSGRESS-ON-COMMER` | Request for the Inspection of Transgress on Commercial Agency | طلب تفتيش للتعدي على وكالة تجارية | commercial-agencies | fixed 750 AED | https://www.moet.gov.ae/en/w/request-for-the-inspection-of-transgress-on-commercial-agency-1 |
| 20 | `commercial-agency-conflict` | `COMMERCIAL-AGENCY-CONFLICT` | Dispute to the Commercial Agencies Committee | طلب عرض نزاع على لجنة الوكالات التجارية | commercial-agencies | fixed 6,000 AED | https://www.moet.gov.ae/en/w/commercial-agency-conflict |
| 21 | `to-whom-it-may-concern-certificate` | `TO-WHOM-IT-MAY-CONCERN-CERTIFICATE` | To whom it may concern certificate | شهادة لمن يهمه الأمر أو تعميم على الجمارك | commercial-agencies | none | https://www.moet.gov.ae/en/w/to-whom-it-may-concern-certificate |
| 22 | `commercial-agency-inquiry` | `COMMERCIAL-AGENCY-INQUIRY` | Enquire About Commercial Agency | الإستعلام عن قيد وكالة تجارية | commercial-agencies | fixed 150 AED | https://www.moet.gov.ae/en/w/commercial-agency-inquiry |
| 23 | `request-to-register-natural-persons-in-the-practicing-auditors-register` | `REQUEST-TO-REGISTER-NATURAL-PERSONS-IN-THE-PRACTIC` | Auditor Register – Individuals | قيد مدقق حسابات - افراد | auditing-accounts | from 100 AED | https://www.moet.gov.ae/en/w/request-to-register-natural-persons-in-the-practicing-auditors-register |
| 24 | `request-to-register-national-auditing-companies-in-the-auditors-register` | `REQUEST-TO-REGISTER-NATIONAL-AUDITING-COMPANIES-IN` | Professional License-local accounting firm | ترخيص مهني - مكتب محاسبة - محلي | auditing-accounts | from 100 AED | https://www.moet.gov.ae/en/w/request-to-register-national-auditing-companies-in-the-auditors-register |
| 25 | `request-to-register-foreign-auditing-companies-branches-in-the-auditors-register` | `REQUEST-TO-REGISTER-FOREIGN-AUDITING-COMPANIES-BRA` | Professional License - Accounting Firm - Branch of a Foreign Accounting Firm | ترخيص مهني - مكتب محاسبة - فرع مكتب محاسبة أجنبي | auditing-accounts | from 100 AED | https://www.moet.gov.ae/en/w/request-to-register-foreign-auditing-companies-branches-in-the-auditors-register |
| 26 | `request-to-move-natural-persons-to-the-register-of-non-practicing-auditors` | `REQUEST-TO-MOVE-NATURAL-PERSONS-TO-THE-REGISTER-OF` | Request for temporary suspension of professional license - Chartered Accountant | طلب الوقف المؤقت لترخيص مهني - محاسب قانوني | auditing-accounts | fixed 100 AED | https://www.moet.gov.ae/en/w/request-to-move-natural-persons-to-the-register-of-non-practicing-auditors |
| 27 | `request-to-move-natural-persons-from-non-practicing-auditors-to-the-auditors-register` | `REQUEST-TO-MOVE-NATURAL-PERSONS-FROM-NON-PRACTICIN` | Request to lift the temporary suspension of a professional license - Chartered Accountant | طلب رفع الوقف المؤقت لترخيص مهني - محاسب قانوني | auditing-accounts | fixed 100 AED | https://www.moet.gov.ae/en/w/request-to-move-natural-persons-from-non-practicing-auditors-to-the-auditors-register |
| 28 | `request-to-register-branches-of-national-auditing-companies-in-the-auditors-register-1` | `REQUEST-TO-REGISTER-BRANCHES-OF-NATIONAL-AUDITING` | Add a branch of local accounting firm | إضافة فرع مكتب محاسبة محلي | auditing-accounts | from 100 AED | https://www.moet.gov.ae/en/w/request-to-register-branches-of-national-auditing-companies-in-the-auditors-register-1 |
| 29 | `request-to-add-branches-of-foreign-auditing-companies-in-the-auditors-register` | `REQUEST-TO-ADD-BRANCHES-OF-FOREIGN-AUDITING-COMPAN` | Add branches to auditors register - Foreign Companies | إضافة فرع مكتب محاسبة أجنبي | auditing-accounts | from 100 AED | https://www.moet.gov.ae/en/w/request-to-add-branches-of-foreign-auditing-companies-in-the-auditors-register |
| 30 | `request-to-amend-change-details-of-registration-of-natural-persons-in-the-auditors-register` | `REQUEST-TO-AMEND-CHANGE-DETAILS-OF-REGISTRATION-OF` | Amend Auditor Register - Individuals | تعديل قيد مدقق حسابات - افراد | auditing-accounts | fixed 100 AED | https://www.moet.gov.ae/en/w/request-to-amend/change-details-of-registration-of-natural-persons-in-the-auditors-register |
| 31 | `request-to-amend-the-registration-of-national-auditing-companies-in-the-auditors-register` | `REQUEST-TO-AMEND-THE-REGISTRATION-OF-NATIONAL-AUDI` | Amend Auditor Register - local accounting firm | تعديل ترخيص مهني - مكتب محاسبة | auditing-accounts | none | https://www.moet.gov.ae/en/w/request-to-amend-the-registration-of-national-auditing-companies-in-the-auditors-register |
| 32 | `request-to-amend-branches-of-foreign-auditing-companies-in-the-auditors-register` | `REQUEST-TO-AMEND-BRANCHES-OF-FOREIGN-AUDITING-COMP` | Amend Auditor Register - Branch of Foreign Accounting Firm | تعديل ترخيص مهني - فرع مكتب محاسبة أجنبي | auditing-accounts | fixed 350 AED | https://www.moet.gov.ae/en/w/request-to-amend-branches-of-foreign-auditing-companies-in-the-auditors-register |
| 33 | `request-to-renew-the-registration-of-natural-persons-in-the-auditors-register` | `REQUEST-TO-RENEW-THE-REGISTRATION-OF-NATURAL-PERSO` | Renewal of professional license - Chartered Accountant | تجديد ترخيص مهني - محاسب قانوني | auditing-accounts | from 100 AED | https://www.moet.gov.ae/en/w/request-to-renew-the-registration-of-natural-persons-in-the-auditors-register |
| 34 | `request-to-renew-the-registration-of-natural-persons-in-the-auditors-register-for-non-practitioner` | `REQUEST-TO-RENEW-THE-REGISTRATION-OF-NATURAL-PE-2` | Renewal of professional license - Chartered Accountant - Temporarily Suspended | تجديد ترخيص مهني - محاسب قانوني - موقوف مؤقتا | auditing-accounts | from 100 AED | https://www.moet.gov.ae/en/w/request-to-renew-the-registration-of-natural-persons-in-the-auditors-register-for-non-practitioner |
| 35 | `request-to-renew-the-registration-of-national-auditing-companies-in-the-auditors-register` | `REQUEST-TO-RENEW-THE-REGISTRATION-OF-NATIONAL-AUDI` | Renewal of a professional license - Local Accounting firm | تجديد ترخيص مهني - مكتب محاسبة - محلي | auditing-accounts | none | https://www.moet.gov.ae/en/w/request-to-renew-the-registration-of-national-auditing-companies-in-the-auditors-register |
| 36 | `request-to-renew-branches-of-foreign-auditing-companies-in-the-auditors-register` | `REQUEST-TO-RENEW-BRANCHES-OF-FOREIGN-AUDITING-COMP` | Renewal of a professional license - branch of foreign accounting firm | تجديد ترخيص مهني - فرع مكتب محاسبة أجنبي | auditing-accounts | fixed 7,500 AED | https://www.moet.gov.ae/en/w/request-to-renew-branches-of-foreign-auditing-companies-in-the-auditors-register |
| 37 | `request-to-cancel-the-registration-of-natural-persons-from-the-auditors-register` | `REQUEST-TO-CANCEL-THE-REGISTRATION-OF-NATURAL-PERS` | Cancellation of a professional license - Chartered Accountant | الغاء ترخيص مهني - محاسب قانوني | auditing-accounts | fixed 1,000 AED | https://www.moet.gov.ae/en/w/request-to-cancel-the-registration-of-natural-persons-from-the-auditors-register |
| 38 | `request-to-cancel-the-registration-of-national-auditing-companies-in-the-auditors-register` | `REQUEST-TO-CANCEL-THE-REGISTRATION-OF-NATIONAL-AUD` | Cancellation of a professional license - Local accounting firm | الغاء ترخيص مهني - مكتب محاسبة محلي | auditing-accounts | fixed 2,000 AED | https://www.moet.gov.ae/en/w/request-to-cancel-the-registration-of-national-auditing-companies-in-the-auditors-register |
| 39 | `request-to-cancel-the-registration-of-foreign-auditing-branches-in-the-auditors-register` | `REQUEST-TO-CANCEL-THE-REGISTRATION-OF-FOREIGN-AUDI` | Cancellation of a professional license - branch of foreign accounting firm | الغاء ترخيص مهني - فرع مكتب محاسبة أجنبي | auditing-accounts | fixed 2,000 AED | https://www.moet.gov.ae/en/w/request-to-cancel-the-registration-of-foreign-auditing-branches-in-the-auditors-register |
| 40 | `issue-a-certificate-to-whom-it-may-concern` | `ISSUE-A-CERTIFICATE-TO-WHOM-IT-MAY-CONCERN` | A certificate to whom it may concern to registered auditors | شهادة لمن يهمه الأمر لمدققي الحسابات | auditing-accounts | fixed 50 AED | https://www.moet.gov.ae/en/w/issue-a-certificate-to-whom-it-may-concern |
| 41 | `attest-auditors-signature-on-audit-reports` | `ATTEST-AUDITORS-SIGNATURE-ON-AUDIT-REPORTS` | Request to attest the signature of a Chartered Accountant | التصديق على توقيع مدقق حسابات | auditing-accounts | fixed 100 AED | https://www.moet.gov.ae/en/w/attest-auditors-signature-on-audit-reports |
| 42 | `submit-a-complaint-against-an-auditor-s` | `SUBMIT-A-COMPLAINT-AGAINST-AN-AUDITOR-S` | Submit a complaint against an auditor's | تقديم شكوى على مدقق حسابات | auditing-accounts | fixed 7,500 AED | https://www.moet.gov.ae/en/w/submit-a-complaint-against-an-auditor-s |
| 43 | `registering-a-patent` | `REGISTERING-A-PATENT` | Registering a Patent | تسجيل براءة اختراع | industrial-property | from 400 AED | https://www.moet.gov.ae/en/w/renew-registration-of-industrial-property-agent-2 |
| 44 | `registering-a-utility-model` | `REGISTERING-A-UTILITY-MODEL` | Registering a Utility Model | تسجيل شهادة منفعة | industrial-property | from 100 AED | https://www.moet.gov.ae/en/w/agent-waiting-shutdown-request |
| 45 | `registering-an-industrial-design` | `REGISTERING-AN-INDUSTRIAL-DESIGN` | Registering an Industrial Design | تسجيل تصميم صناعي | industrial-property | from 100 AED | https://www.moet.gov.ae/en/w/agent-qualification-test-order |
| 46 | `request-for-registering-an-integrated-circuit-layout` | `REQUEST-FOR-REGISTERING-AN-INTEGRATED-CIRCUIT-LAYO` | Request for Registering an Integrated Circuit Layout | تسجيل التصاميم التخطيطية للدوائر المتكاملة | industrial-property | from 100 AED | https://www.moet.gov.ae/en/w/request-for-registering-an-integrated-circuit-layout |
| 47 | `apply-for-linking-industrial-property-user-to-a-patent-application` | `APPLY-FOR-LINKING-INDUSTRIAL-PROPERTY-USER-TO-A-PA` | Linking Industrial Property User to a Patent Application | ربط مستخدم الملكية الصناعية بطلب براءة اختراع | industrial-property | none | https://www.moet.gov.ae/en/w/apply-for-linking-industrial-property-user-to-a-patent-application |
| 48 | `request-for-paying-annuity-fee` | `REQUEST-FOR-PAYING-ANNUITY-FEE` | Paying Annuity Fee | دفع الرسوم السنوية | industrial-property | from 100 AED | https://www.moet.gov.ae/en/w/request-for-paying-annuity-fee |
| 49 | `request-for-submitting-a-third-party-observation` | `REQUEST-FOR-SUBMITTING-A-THIRD-PARTY-OBSERVATION` | Submitting a Third-Party Observation | تقديم ملاحظة من طرف ثالث | industrial-property | none | https://www.moet.gov.ae/en/w/request-for-submitting-a-third-party-observation |
| 50 | `request-for-post-grant-re-examination-in-full` | `REQUEST-FOR-POST-GRANT-RE-EXAMINATION-IN-FULL` | Request for Post-Grant Re-Examination in Full | إعادة الفحص بعد المنح كلياً | industrial-property | from 2,500 AED | https://www.moet.gov.ae/en/w/request-for-post-grant-re-examination-in-full |
| 51 | `request-for-post-grant-re-examination-in-part` | `REQUEST-FOR-POST-GRANT-RE-EXAMINATION-IN-PART` | Request for Post-Grant Re-Examination in Part | إعادة الفحص بعد المنح جزئياَ | industrial-property | from 2,500 AED | https://www.moet.gov.ae/en/w/request-for-post-grant-re-examination-in-part |
| 52 | `request-for-an-extract-of-register` | `REQUEST-FOR-AN-EXTRACT-OF-REGISTER` | Extract of registered Industrial Property | مستخرج من سجل الملكية الصناعية | industrial-property | none | https://www.moet.gov.ae/en/w/request-for-an-extract-of-register |
| 53 | `request-for-registering-a-license` | `REQUEST-FOR-REGISTERING-A-LICENSE` | Registering a License | تسجيل ترخيص الملكية الصناعية | industrial-property | from 200 AED | https://www.moet.gov.ae/en/w/request-for-registering-a-license |
| 54 | `request-for-terminating-a-license` | `REQUEST-FOR-TERMINATING-A-LICENSE` | Terminating a License of registered Industrial Property | إنهاء ترخيص الملكية الصناعية | industrial-property | from 100 AED | https://www.moet.gov.ae/en/w/request-for-terminating-a-license |
| 55 | `request-for-registering-a-pledge` | `REQUEST-FOR-REGISTERING-A-PLEDGE` | Registering a Pledge of Industrial Property | تسجيل تعهد ملكية صناعية | industrial-property | from 200 AED | https://www.moet.gov.ae/en/w/request-for-registering-a-pledge |
| 56 | `request-for-terminating-a-pledge` | `REQUEST-FOR-TERMINATING-A-PLEDGE` | Terminating a Pledge of Industrial property | إنهاء تعهد ملكية صناعية | industrial-property | from 100 AED | https://www.moet.gov.ae/en/w/request-for-terminating-a-pledge |
| 57 | `apply-for-agent-registration-2` | `APPLY-FOR-AGENT-REGISTRATION-2` | Registering an IP Agent | تسجيل وكيل ملكية صناعية | industrial-property | from 2,000 AED | https://www.moet.gov.ae/en/w/apply-for-agent-registration-2 |
| 58 | `registered-industrial-property-agents-list` | `REGISTERED-INDUSTRIAL-PROPERTY-AGENTS-LIST` | Registered Industrial Property Agents List | قائمة وكلاء الملكية الصناعية المسجلين | industrial-property | none | https://www.moet.gov.ae/en/w/registered-industrial-property-agents-list |
| 59 | `request-for-designating-an-ip-agent` | `REQUEST-FOR-DESIGNATING-AN-IP-AGENT` | Designating an IP Agent | تعيين وكيل ملكية صناعية | industrial-property | fixed 1,000 AED | https://www.moet.gov.ae/en/w/request-for-designating-an-ip-agent |
| 60 | `industrial-property-digital-library-2` | `INDUSTRIAL-PROPERTY-DIGITAL-LIBRARY-2` | Industrial Property Digital Library | المكتبة الرقمية للملكية الصناعية | industrial-property | — | https://www.moet.gov.ae/en/w/industrial-property-digital-library-2 |
| 61 | `register-branch-of-foreign-establishment-1` | `REGISTER-BRANCH-OF-FOREIGN-ESTABLISHMENT-1` | Foreign Entity Branch Registration | قيد فرع شركة أجنبية | foreign-company-branches | from 3,500 AED | https://www.moet.gov.ae/en/w/register-branch-of-foreign-establishment-1 |
| 62 | `foreign-company-branch-amendment` | `FOREIGN-COMPANY-BRANCH-AMENDMENT` | Foreign Entity branch amendment | تعديل قيد فرع شركة أجنبية | foreign-company-branches | fixed 1,500 AED | https://www.moet.gov.ae/en/w/foreign-company-branch-amendment |
| 63 | `foreign-company-branch-renewal` | `FOREIGN-COMPANY-BRANCH-RENEWAL` | Foreign Entity Branch Renewal | تجديد قيد فرع شركة أجنبية | foreign-company-branches | fixed 7,500 AED | https://www.moet.gov.ae/en/w/foreign-company-branch-renewal |
| 64 | `foreign-company-branch-registration-freeze` | `FOREIGN-COMPANY-BRANCH-REGISTRATION-FREEZE` | Foreign Entity Branch Registration Freeze | تجميد قيد فرع شركة أجنبية | foreign-company-branches | fixed 7,500 AED | https://www.moet.gov.ae/en/w/foreign-company-branch-registration-freeze |
| 65 | `request-to-cancel-a-foreign-branch` | `REQUEST-TO-CANCEL-A-FOREIGN-BRANCH` | Foreign Entity branch cancellation | إلغاء قيد فرع شركة أجنبية | foreign-company-branches | none | https://www.moet.gov.ae/en/w/request-to-cancel-a-foreign-branch |
| 66 | `request-to-re-register-a-foreign-branch` | `REQUEST-TO-RE-REGISTER-A-FOREIGN-BRANCH` | Re-register Entity Foreign Branch | إعادة قيد فرع شركة أجنبية ملغاه | foreign-company-branches | fixed 7,500 AED | https://www.moet.gov.ae/en/w/request-to-re-register-a-foreign-branch |
| 67 | `request-to-merge-or-acquisition-foreign-companies` | `REQUEST-TO-MERGE-OR-ACQUISITION-FOREIGN-COMPANIES` | Merge (or acquisition) foreign Entity | إندماج أو إستحواذ لفروع شركة أجنبية | foreign-company-branches | from 7,500 AED | https://www.moet.gov.ae/en/w/request-to-merge-or-acquisition-foreign-companies |
| 68 | `to-whom-it-may-concern-certificate-for-foreign-company-branch-not-registered` | `TO-WHOM-IT-MAY-CONCERN-CERTIFICATE-FOR-FOREIGN-COM` | To Whom it May Concern Certificate for Foreign Entity Branch (Not Registered) | شهادة لمن يهمه الأمر لفرع شركة أجنبية (غير مقيدة) | foreign-company-branches | none | https://www.moet.gov.ae/en/w/to-whom-it-may-concern-certificate-for-foreign-company-branch-not-registered- |
| 69 | `foreign-company-branch-inquiry` | `FOREIGN-COMPANY-BRANCH-INQUIRY` | Foreign Entity Branch Inquiry | الإستعلام عن فرع شركة أجنبية | foreign-company-branches | none | https://www.moet.gov.ae/en/w/foreign-company-branch-inquiry |
| 70 | `the-national-programme-for-small-and-medium-enterprises` | `THE-NATIONAL-PROGRAMME-FOR-SMALL-AND-MEDIUM-ENTERP` | The National Programme for Small and Medium Enterprises | عضوية البرنامج الوطني للمشاريع والمنشآت الصغيرة والمتوسطة | smes | none | https://www.moet.gov.ae/en/w/the-national-programme-for-small-and-medium-enterprises |
| 71 | `register-compilations` | `REGISTER-COMPILATIONS` | Intellectual Works Rights Registration | تسجيل حقوق المصنفات الفكرية | intellectual-works | from 50 AED | https://www.moet.gov.ae/en/w/register-compilations-%C2%A0 |
| 72 | `add-material-application` | `ADD-MATERIAL-APPLICATION` | Amendment of Certificate of Intellectual Works Rights Registration | تعديل شهادة تسجيل حقوق المصنفات الفكرية | intellectual-works | none | https://www.moet.gov.ae/en/w/add-material-application |
| 73 | `register-new-contract` | `REGISTER-NEW-CONTRACT` | Registration Service for Importers and Distributors of Intellectual Works | تسجيل مستوردي وموزعي المصنفات الفكرية | intellectual-works | fixed 350 AED | https://www.moet.gov.ae/en/w/register-new-contract |
| 74 | `register-importer-and-distributor-copyright` | `REGISTER-IMPORTER-AND-DISTRIBUTOR-COPYRIGHT` | Company Registration for Importers and Distributors of Intellectual Works | قيد شركات مستوردي وموزعي المصنفات الفكرية | intellectual-works | none | https://www.moet.gov.ae/en/w/register-importer-and-distributor-copyright |
| 75 | `licensing-registration` | `LICENSING-REGISTRATION` | Compulsory Licensing | ترخيص اجباري للنسخ أو الترجمة ، أو نسخة قابلة للنفاذ | intellectual-works | from 750 AED | https://www.moet.gov.ae/en/w/licensing-registration |
| 76 | `copyright-infringement` | `COPYRIGHT-INFRINGEMENT` | Complaints of Copyright Infringement | شكاوى إنتهاك الحقوق | intellectual-works | from 100 AED | https://www.moet.gov.ae/en/w/copyright-infringement |
| 77 | `technical-support-1` | `TECHNICAL-SUPPORT-1` | Customer Support | دعم المتعاملين | customer-service | none | https://www.moet.gov.ae/en/w/technical-support-1 |
| 78 | `competition-fine-payments` | `COMPETITION-FINE-PAYMENTS` | Competition Fine Payments | دفع غرامات المنافسة | competition | none | https://www.moet.gov.ae/en/w/competition-fine-payments |
| 79 | `register-trademark` | `REGISTER-TRADEMARK` | Register Trademark | قيد علامة تجارية | trademarks | from 750 AED | https://www.moet.gov.ae/en/w/register-trademark%C2%A0 |
| 80 | `international-trademark-registration-madrid-protocol` | `INTERNATIONAL-TRADEMARK-REGISTRATION-MADRID-PROTOC` | International trademark registration (Madrid Protocol) | تسجيل العلامات التجارية الدولية ( بروتوكول مدريد) | trademarks | fixed 400 AED | https://www.moet.gov.ae/en/w/international-trademark-registration-madrid-protocol- |
| 81 | `trademark-product-modification` | `TRADEMARK-PRODUCT-MODIFICATION` | Trademark Product Modification | تعديل بيان المنتجات | trademarks | fixed 1,100 AED | https://www.moet.gov.ae/en/w/trademark-product-modification |
| 82 | `trademark-logo-modification-2` | `TRADEMARK-LOGO-MODIFICATION-2` | Trademark Logo Modification | تعديل شكل العلامة | trademarks | fixed 1,100 AED | https://www.moet.gov.ae/en/w/trademark-logo-modification-2 |
| 83 | `amend-trademark-owner-information-1` | `AMEND-TRADEMARK-OWNER-INFORMATION-1` | Amend Trademark Owner Information | تعديل بيانات مالك العلامة التجارية | trademarks | fixed 1,100 AED | https://www.moet.gov.ae/en/w/amend-trademark-owner-information-1 |
| 84 | `renew-registration-of-trademark` | `RENEW-REGISTRATION-OF-TRADEMARK` | Renew Registration of Trademark | تجديد قيد علامة تجارية | trademarks | from 750 AED | https://www.moet.gov.ae/en/w/renew-registration-of-trademark |
| 85 | `trademark-inquiry-for-government-1` | `TRADEMARK-INQUIRY-FOR-GOVERNMENT-1` | Trademark Inquiry for Government | استعلام عن العلامات التجارية - حكومي | trademarks | none | https://www.moet.gov.ae/en/w/trademark-inquiry-for-government-1 |
| 86 | `enquire-about-registration-of-trademarks` | `ENQUIRE-ABOUT-REGISTRATION-OF-TRADEMARKS` | Enquire About Registration of Trademarks | استعلام عن تسجيل العلامات التجارية | trademarks | fixed 350 AED | https://www.moet.gov.ae/en/w/enquire-about-registration-of-trademarks |
| 87 | `request-to-pledge-trademark` | `REQUEST-TO-PLEDGE-TRADEMARK` | Pledge Trademark | رهن علامة تجارية | trademarks | fixed 2,000 AED | https://www.moet.gov.ae/en/w/request-to-pledge-trademark |
| 88 | `transfer-trademark` | `TRANSFER-TRADEMARK` | Transfer Trademark | نقل ملكية علامة تجارية | trademarks | from 750 AED | https://www.moet.gov.ae/en/w/transfer-trademark%C2%A0 |
| 89 | `change-trademark-agent` | `CHANGE-TRADEMARK-AGENT` | Change Trademark Agent | تغيير وكيل تسجيل علامة | trademarks | fixed 1,100 AED | https://www.moet.gov.ae/en/w/change-trademark-agent |
| 90 | `unregistered-trademarks-cancellation` | `UNREGISTERED-TRADEMARKS-CANCELLATION` | Unregistered Trademarks Cancellation | إلغاء علامة تجارية غير مسجلة | trademarks | none | https://www.moet.gov.ae/en/w/unregistered-trademarks-cancellation |
| 91 | `trademark-cancellation-pursuant-to-article-20-bis` | `TRADEMARK-CANCELLATION-PURSUANT-TO-ARTICLE-20-BIS` | Trademark Cancellation Pursuant to Article (24) bis | شطب علامة تجارية وفقاً للمادة (24) | trademarks | fixed 7,500 AED | https://www.moet.gov.ae/en/w/trademark-cancellation-pursuant-to-article-20-bis |
| 92 | `trademark-mortgage-cancellation` | `TRADEMARK-MORTGAGE-CANCELLATION` | Trademark Mortgage Cancellation | إلغاء الرهن لعلامة تجارية | trademarks | fixed 1,100 AED | https://www.moet.gov.ae/en/w/trademark-mortgage-cancellation |
| 93 | `submit-a-power-of-attorney` | `SUBMIT-A-POWER-OF-ATTORNEY` | Submit a Power of Attorney | تقديم وكالة قانونية بعد مرحلة الإيداع | trademarks | none | https://www.moet.gov.ae/en/w/%C2%A0submit-a-power-of-attorney |
| 94 | `submit-a-priority-document` | `SUBMIT-A-PRIORITY-DOCUMENT` | Submit a Priority Document | تقديم مستند أولوية بعد مرحلة الإيداع | trademarks | none | https://www.moet.gov.ae/en/w/submit-a-priority-document |
| 95 | `licence-use-of-trademark` | `LICENCE-USE-OF-TRADEMARK` | Licence use of Trademark | ترخيص استعمال علامة تجارية | trademarks | fixed 2,000 AED | https://www.moet.gov.ae/en/w/licence-use-of-trademark |
| 96 | `license-usage-of-internal-trademark` | `LICENSE-USAGE-OF-INTERNAL-TRADEMARK` | License Usage of Internal Trademark | ترخيص استعمال علامة تجارية بالباطن | trademarks | fixed 2,000 AED | https://www.moet.gov.ae/en/w/license-usage-of-internal-trademark |
| 97 | `trademark-license-cancellation` | `TRADEMARK-LICENSE-CANCELLATION` | Trademark License Cancellation | إلغاء ترخيص باستعمال علامة تجارية | trademarks | fixed 1,100 AED | https://www.moet.gov.ae/en/w/trademark-license-cancellation |
| 98 | `pay-publishing-fees-for-trademark-registration` | `PAY-PUBLISHING-FEES-FOR-TRADEMARK-REGISTRATION` | Pay Publishing Fees For Trademark Registration | دفع رسوم النشر لتسجيل علامة تجارية | trademarks | fixed 750 AED | https://www.moet.gov.ae/en/w/pay-publishing-fees-for-trademark-registration |
| 99 | `pay-registration-fees-for-trademark` | `PAY-REGISTRATION-FEES-FOR-TRADEMARK` | Pay Registration Fees For Trademark | دفع رسوم التسجيل لعلامة تجارية | trademarks | fixed 7,500 AED | https://www.moet.gov.ae/en/w/pay-registration-fees-for-trademark |
| 100 | `trademark-agent-registration` | `TRADEMARK-AGENT-REGISTRATION` | Trademark Agent Registration | قيد وكيل تسجيل العلامات التجارية | trademarks | fixed 7,500 AED | https://www.moet.gov.ae/en/w/trademark-agent-registration |
| 101 | `trademark-agent-registration-renewal` | `TRADEMARK-AGENT-REGISTRATION-RENEWAL` | Trademark Agent Registration Renewal | تجديد قيد وكيل تسجيل العلامات التجارية | trademarks | fixed 7,500 AED | https://www.moet.gov.ae/en/w/trademark-agent-registration-renewal |
| 102 | `trademark-agent-registration-modification` | `TRADEMARK-AGENT-REGISTRATION-MODIFICATION` | Trademark Agent Registration Modification | تعديل بيانات قيد وكيل تسجيل العلامات التجارية | trademarks | none | https://www.moet.gov.ae/en/w/trademark-agent-registration-modification |
| 103 | `trademark-agent-registration-cancellation` | `TRADEMARK-AGENT-REGISTRATION-CANCELLATION` | Trademark Agent Registration Cancellation | إلغاء قيد وكيل تسجيل العلامات التجارية | trademarks | none | https://www.moet.gov.ae/en/w/trademark-agent-registration-cancellation |
| 104 | `grievance-request-against-the-department-s-decision-regarding-a-trademark` | `GRIEVANCE-REQUEST-AGAINST-THE-DEPARTMENT-S-DECISIO` | Grievance Request Against the Department's Decision Regarding a Trademark | تظلم من قرار الإدارة بشأن علامة تجارية | trademarks | from 1,850 AED | https://www.moet.gov.ae/en/w/grievance-request-against-the-department-s-decision-regarding-a-trademark |
| 105 | `objection-to-the-acceptance-of-a-trademark-registration` | `OBJECTION-TO-THE-ACCEPTANCE-OF-A-TRADEMARK-REGISTR` | Objection to the Acceptance of a Trademark Registration | طلب اعتراض على قبول تسجيل علامة تجارية | trademarks | fixed 7,500 AED | https://www.moet.gov.ae/en/w/objection-to-the-acceptance-of-a-trademark-registration |
| 106 | `request-a-hearing-regarding-a-trademark-objector` | `REQUEST-A-HEARING-REGARDING-A-TRADEMARK-OBJECTOR` | Request a Hearing Regarding a Trademark - Objector | تحديد جلسة استماع على علامة تجارية - المعترض | trademarks | fixed 350 AED | https://www.moet.gov.ae/en/w/request-a-hearing-regarding-a-trademark-objector |
| 107 | `request-a-hearing-regarding-a-trademark-objectee` | `REQUEST-A-HEARING-REGARDING-A-TRADEMARK-OBJECTEE` | Request a Hearing Regarding a Trademark - Objectee | تحديد جلسة استماع - المعترض ضده | trademarks | fixed 350 AED | https://www.moet.gov.ae/en/w/request-a-hearing-regarding-a-trademark-objectee |
| 108 | `complaints-against-trademark-infringement` | `COMPLAINTS-AGAINST-TRADEMARK-INFRINGEMENT` | Complaints against Trademark Infringement | شكاوى التعدي على علامة تجارية | trademarks | fixed 2,250 AED | https://www.moet.gov.ae/en/w/complaints-against-trademark-infringement |
| 109 | `trademark-information-certificate` | `TRADEMARK-INFORMATION-CERTIFICATE` | Trademark Information Certificate | إصدار شهادة بيانات العلامة | trademarks | fixed 150 AED | https://www.moet.gov.ae/en/w/trademark-information-certificate |
| 110 | `to-whom-it-may-concern-certificate-unregistered-trademark` | `TO-WHOM-IT-MAY-CONCERN-CERTIFICATE-UNREGISTERED-TR` | To Whom It May Concern Certificate - Unregistered Trademark | إصدار شهادة لمن يهمه الأمر - علامة غير مسجلة | trademarks | fixed 150 AED | https://www.moet.gov.ae/en/w/to-whom-it-may-concern-certificate-unregistered-trademark |
| 111 | `to-whom-it-may-concern-certificate-registered-trademark` | `TO-WHOM-IT-MAY-CONCERN-CERTIFICATE-REGISTERED-TRAD` | To Whom It May Concern Certificate - Registered Trademark | إصدار شهادة لمن يهمه الأمر - علامة مسجلة | trademarks | fixed 150 AED | https://www.moet.gov.ae/en/w/to-whom-it-may-concern-certificate-registered-trademark |
| 112 | `copy-of-trademark-registration-certificate` | `COPY-OF-TRADEMARK-REGISTRATION-CERTIFICATE` | Copy of Trademark Registration Certificate | إصدار صورة طبق الأصل من شهادة التسجيل | trademarks | fixed 150 AED | https://www.moet.gov.ae/en/w/copy-of-trademark-registration-certificate |
| 113 | `copy-of-trademark-renewal-certificate` | `COPY-OF-TRADEMARK-RENEWAL-CERTIFICATE` | Copy of Trademark Renewal Certificate | إصدار صورة طبق الأصل من شهادة التجديد | trademarks | fixed 150 AED | https://www.moet.gov.ae/en/w/copy-of-trademark-renewal-certificate |
| 114 | `cancel-trademark` | `CANCEL-TRADEMARK` | Cancel Trademark | شطب العلامه بطلب من المالك | trademarks | fixed 750 AED | https://www.moet.gov.ae/en/w/cancel-trademark |
| 115 | `responding-to-an-objection-against-the-acceptance-of-trademark-registration` | `RESPONDING-TO-AN-OBJECTION-AGAINST-THE-ACCEPTANCE` | Responding to an Objection against the Acceptance of Trademark Registration | الرد على الاعتراض على قبول تسجيل علامة تجارية | trademarks | none | https://www.moet.gov.ae/en/w/responding-to-an-objection-against-the-acceptance-of-trademark-registration |
| 116 | `aml-fines-payments-1` | `AML-FINES-PAYMENTS-1` | AML Fines Payments | دفع غرامات مواجهة غسل الأموال | anti-money-laundering | none | https://www.moet.gov.ae/en/w/aml-fines-payments-1 |
| 117 | `apply-for-job` | `APPLY-FOR-JOB` | Apply For Job | التقديم على وظيفة | human-resources | — | https://www.moet.gov.ae/en/services (listing entry only) |
