# API Client
The backend service exposes its API via Swagger.
You can view all the API endpoints by visiting Swagger UI at `/swagger/index.html`.

A generate RTK Query client is used to make API calls and take care of data caching.
To regenerate the client launch the service with `dotnet run` and then execute `yarn swaggergen`.
The configuration can be found in `openapi-config.js`. It generates
`app/store/generatedServiceApi.ts`; application imports should use
`app/store/serviceApi.ts`, which applies the custom cache rules and compatibility
hooks without modifying the generated file.

Question reporting has a separate generated endpoint file that injects into the
same base API. Regenerate it with
`yarn rtk-query-codegen-openapi openapi-question-reports-config.js`, or use
`scripts/refresh_swagger.sh` to regenerate both clients.

Docs: https://redux-toolkit.js.org/rtk-query/usage/code-generation
