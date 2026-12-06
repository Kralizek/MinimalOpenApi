### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|--------------------
MOA018 | MinimalOpenAPI | Warning | Unsupported response media type
MOA019 | MinimalOpenAPI | Error | Unresolved response reference
MOA020 | MinimalOpenAPI | Error | Missing referenced contracts
MOA021 | MinimalOpenAPI | Error | Referenced contracts generated from a different document
MOA022 | MinimalOpenAPI | Error | Invalid Generate value
MOA023 | MinimalOpenAPI | Error | Invalid type mapping configuration
MOA024 | MinimalOpenAPI | Error | Unresolved CLR type
MOA025 | MinimalOpenAPI | Error | Unsupported schema union
MOA026 | MinimalOpenAPI | Error | Schema unions require System.Text.Json 11
MOA027 | MinimalOpenAPI | Warning | Generated endpoints are not visible to other source generators (an error when publishing with Native AOT or trimming)
MOA028 | MinimalOpenAPI | Error | Referenced generated endpoints do not support Native AOT
MOA029 | MinimalOpenAPI | Warning | Multipart form bound with reflection at run time (an error when publishing with Native AOT or trimming)
MOA030 | MinimalOpenAPI | Error | Native publishing with the Request Delegate Generator disabled
MOA031 | MinimalOpenAPI | Warning | Generated endpoints are not registered for validation
MOA032 | MinimalOpenAPI | Warning | Several AddValidation() call sites in one project
MOA033 | MinimalOpenAPI | Warning | Generated endpoints are not validated in single-phase generation
