var builder = DistributedApplication.CreateBuilder(args);

// PBI-02 adds the HAPI FHIR server and PostgreSQL here.

builder.AddDotnetProject("api", "../GlucoInsight.Api/GlucoInsight.Api.csproj");

builder.AddDotnetProject("ingestion", "../GlucoInsight.Ingestion/GlucoInsight.Ingestion.csproj");

builder.Build().Run();
