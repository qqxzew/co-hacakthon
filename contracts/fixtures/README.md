# Fixtures

Example payloads that match `../realtime.ts` and `../openapi.yaml`.

- **Frontend:** mocks replay `mock-lesson.json` and serve the other files.
- **Backend:** `ContractTests` deserialize every file into C# records and round-trip it back to identical JSON.
- **Shared engine test:** `engine-golden.json` is run by both the C# engine and the Rust `sim/`.

## Conventions
- **`$ref`:** a value `{ "$ref": "file.json" }` is replaced by the content of that file. Loaders must resolve this.
- **Relative times:** in `mock-lesson.json`, time strings like `"+20000"` mean "event time + 20 000 ms". The mock converts them to ISO strings.
- **Ownership:** only the backend edits fixtures. Every contract change updates or adds fixtures in the same PR.
