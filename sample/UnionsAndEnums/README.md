# UnionsAndEnums sample

Native C# schema unions and generated enums in handler signatures: as JSON request and response payloads,
and as route, query, header and multipart inputs. The handlers depend on an `IPetRepository` interface, so
they can be unit-tested with a fake or a mock (see [Unit-testing handlers](../../docs/testing-handlers.md)).

| Operation | Shows |
|-----------|-------|
| `GET /shelters/{region}/pets` | Generated enums bound from the route (`Region`), an array query parameter (`status`) and a header (`X-Sort`); a `Pet[]` of `oneOf` unions in the response. |
| `POST /shelters/{region}/pets` | A `oneOf` union (`Pet`: `Dog` or `Cat`) as the JSON request body; a schema-less `BadRequestProblem`. |
| `POST /pets/{id}/adoption` | A union with a generated enum case (`AdoptionOutcome`: `PetStatus` or `Adoption`) as the response payload; a schema-backed `NotFoundProblem`. |
| `POST /pets/{id}/photos` | A multipart form with a file, a generated enum field and a nested record with an enum. |

The project targets `net10.0` and `net11.0`. Schema unions need the System.Text.Json 11 union API, so the
`net10.0` build references the `System.Text.Json` 11 package; `net11.0` has it in the framework.

```shell
dotnet run --project sample/UnionsAndEnums -f net10.0 --urls http://localhost:5000
curl -X POST http://localhost:5000/shelters/north-east/pets -H 'Content-Type: application/json' -d '{"name":"Rex","breed":"Husky"}'
curl -X POST http://localhost:5000/shelters/north-east/pets -H 'Content-Type: application/json' -d '{"name":"Mog","lives":9}'
curl 'http://localhost:5000/shelters/north-east/pets?status=available' -H 'X-Sort: name'
curl -X POST http://localhost:5000/pets/1/adoption -H 'Content-Type: application/json' -d '{"adopter":"Ada"}'
curl -X POST http://localhost:5000/pets/1/adoption -H 'Content-Type: application/json' -d '{"adopter":"Bob"}'
curl -X POST http://localhost:5000/pets/1/photos -F photo=@README.md -F status=on-hold -F details.takenBy=Ada
```

The second adoption returns `"adopted"`: the enum case of the `AdoptionOutcome` union, written with its
authored value.
