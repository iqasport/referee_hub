# API Client
The backend service exposes its API via Swagger.
You can view all the API endpoints by visiting Swagger UI at `/swagger/index.html`.

A generate RTK Query client is used to make API calls and take care of data caching.
To regenerate the client launch the service with `dotnet run` and then execute `yarn swaggergen`.
The configurations are in `openapi-config.js` and `openapi-practices-config.js`. Practice operations are generated separately in `teamPracticesApi.ts`; both clients use the shared base API.

Docs: https://redux-toolkit.js.org/rtk-query/usage/code-generation
