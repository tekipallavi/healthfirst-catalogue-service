# healthfirst-catalogue-service

Catalogue API for creating products and returning the product list.

## Azure SQL setup

Keep real connection strings out of checked-in configuration. For local
development, initialize .NET user-secrets once and set the database connection:

```sh
dotnet user-secrets init --project src/CatalogueService.Api
dotnet user-secrets set "ConnectionStrings:Catalogue" "<your Azure SQL connection string>" --project src/CatalogueService.Api
```

Install the EF Core command-line tool if needed, then create or update the
database schema using the checked-in migration:

```sh
dotnet tool install --global dotnet-ef --version 10.0.14
ASPNETCORE_ENVIRONMENT=Development dotnet ef database update \
  --project src/CatalogueService.Infrastructure \
  --startup-project src/CatalogueService.Api
```

The checked-in migrations create the `Products`, `ProductImages`, and
`ExportRequestTable` tables. Run the API with the Development environment after
setting the secret. The API does not create or update the database automatically
at startup.

## Azure Service Bus setup

The offline export endpoint sends an `ExportRequested` message and waits for
Service Bus to acknowledge it before saving the export request to SQL. These are
separate operations: if SQL saving fails after a successful send, the message
will remain in the queue and needs manual cleanup. A queue consumer must retry
messages whose export request is not yet visible in SQL.

Configure a Service Bus SAS connection string from a policy with **Send**
permission and the name of the existing queue. Do not commit the connection
string. For local development, set these user-secrets:

```sh
dotnet user-secrets set "ConnectionStrings:ServiceBus" "<Service Bus SAS connection string>" --project src/CatalogueService.Api
dotnet user-secrets set "ServiceBus:QueueName" "<existing queue name>" --project src/CatalogueService.Api
```

In Azure, set `ConnectionStrings__ServiceBus` and `ServiceBus__QueueName` as
application settings. The API requires both settings at startup.
