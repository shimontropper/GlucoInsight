var builder = DistributedApplication.CreateBuilder(args);

// ---------------------------------------------------------------------------
// PostgreSQL: one server, two databases.
//   glucoinsight -> our analytics schema (PBI-04)
//   hapi         -> internal storage of the HAPI FHIR server
// The data volume keeps data between runs.
// ---------------------------------------------------------------------------
var postgres = builder.AddPostgres("postgres")
    .WithDataVolume("glucoinsight-postgres-data");

var analyticsDb = postgres.AddDatabase("glucoinsight");
var fhirDb = postgres.AddDatabase("hapi");

// ---------------------------------------------------------------------------
// HAPI FHIR server (R4), stored in the "hapi" PostgreSQL database.
// Exposed on http://localhost:8090/fhir
// ---------------------------------------------------------------------------
var postgresEndpoint = postgres.Resource.PrimaryEndpoint;

var fhir = builder.AddContainer("fhir", "hapiproject/hapi", "v8.12.0-2")
    .WithHttpEndpoint(port: 8090, targetPort: 8080, name: "http")
    .WithEnvironment("hapi.fhir.fhir_version", "R4")
    .WithEnvironment("spring.datasource.url", ReferenceExpression.Create(
        $"jdbc:postgresql://{postgresEndpoint.Property(EndpointProperty.Host)}:{postgresEndpoint.Property(EndpointProperty.Port)}/hapi"))
    .WithEnvironment("spring.datasource.username", "postgres")
    .WithEnvironment("spring.datasource.password", postgres.Resource.PasswordParameter)
    .WithEnvironment("spring.datasource.driverClassName", "org.postgresql.Driver")
    .WithEnvironment("spring.jpa.properties.hibernate.dialect", "ca.uhn.fhir.jpa.model.dialect.HapiFhirPostgresDialect")
    .WithHttpHealthCheck("/fhir/metadata")
    .WaitFor(fhirDb);

var fhirBaseUrl = ReferenceExpression.Create($"{fhir.GetEndpoint("http")}/fhir");

// ---------------------------------------------------------------------------
// Our services
// ---------------------------------------------------------------------------
builder.AddDotnetProject("api", "../GlucoInsight.Api/GlucoInsight.Api.csproj")
    .WithReference(analyticsDb)
    .WaitFor(analyticsDb);

builder.AddDotnetProject("ingestion", "../GlucoInsight.Ingestion/GlucoInsight.Ingestion.csproj")
    .WithReference(analyticsDb)
    .WithEnvironment("Fhir__BaseUrl", fhirBaseUrl)
    .WaitFor(analyticsDb)
    .WaitFor(fhir);

builder.Build().Run();
