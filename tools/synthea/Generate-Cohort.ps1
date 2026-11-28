<#
.SYNOPSIS
    Generates a repeatable synthetic cohort of patients with type 2 diabetes using Synthea (FHIR R4).

.DESCRIPTION
    1. Downloads Synthea (pinned version) once into tools/synthea/ and checks its SHA-256.
    2. Runs Synthea with a fixed seed, clinician seed and reference date, so the same
       parameters always produce the same patients.
    3. Keeps only patients with an active type 2 diabetes condition (keep-diabetes.json).
    4. Writes FHIR R4 transaction bundles to data/synthea/<name>/fhir (git-ignored).

    SYNTHETIC DATA ONLY. Not real patients. Not for clinical use.

.EXAMPLE
    .\tools\synthea\Generate-Cohort.ps1 -Population 100 -Name dev
#>
[CmdletBinding()]
param(
    # Number of kept (diabetic) patients to generate.
    [ValidateRange(1, 100000)]
    [int]$Population = 100,

    # Seed for the patient population. Same seed + same parameters = same patients.
    [long]$Seed = 42,

    # Seed for clinicians/providers.
    [long]$ClinicianSeed = 42,

    # "Today" for the simulation (yyyyMMdd). Fixed so results do not change with the calendar.
    [ValidatePattern('^\d{8}$')]
    [string]$ReferenceDate = '20260101',

    # Years of medical history to export per patient (smaller = less disk space).
    [ValidateRange(1, 100)]
    [int]$YearsOfHistory = 5,

    # Age range of generated patients ("min-max"). Synthea fixes each patient's age before
    # simulating, then retries until the keep rule matches. Type 2 diabetes is rare in children,
    # so very young slots fail after many attempts; an adult range avoids that.
    [ValidatePattern('^\d{1,3}-\d{1,3}$')]
    [string]$AgeRange = '30-90',

    # US state used for demographics and facilities.
    [string]$State = 'Massachusetts',

    # Output folder name under data/synthea/.
    [ValidatePattern('^[A-Za-z0-9_-]+$')]
    [string]$Name = 'dev'
)

$ErrorActionPreference = 'Stop'

$SyntheaVersion = 'v4.0.0'
$JarUrl = "https://github.com/synthetichealth/synthea/releases/download/$SyntheaVersion/synthea-with-dependencies.jar"
$JarSha256 = 'ed43c20ad40ba5c3bc724503a5af032715fe3c491620b766148e7c2361e6ecc1'

# FHIR resource types we do not need for analytics. Billing resources (Claim,
# ExplanationOfBenefit) are the largest part of Synthea output.
$ExcludedResources = 'Claim,ExplanationOfBenefit,Provenance,ImagingStudy,Media'

$ToolDir = $PSScriptRoot
$RepoRoot = (Resolve-Path (Join-Path $ToolDir '..\..')).Path
$JarPath = Join-Path $ToolDir "synthea-$SyntheaVersion.jar"
$KeepModule = Join-Path $ToolDir 'keep-diabetes.json'
$OutputDir = Join-Path $RepoRoot "data\synthea\$Name"

# --- 1. Java ---------------------------------------------------------------
if (-not (Get-Command java -ErrorAction SilentlyContinue)) {
    throw 'Java was not found on PATH. Synthea needs Java 17 or newer.'
}

# --- 2. Synthea jar (download once, verify checksum) -------------------------
if (-not (Test-Path $JarPath)) {
    Write-Host "Downloading Synthea $SyntheaVersion (~200 MB)..."
    $tmp = "$JarPath.download"
    Invoke-WebRequest -Uri $JarUrl -OutFile $tmp -UseBasicParsing
    Move-Item $tmp $JarPath -Force
}
$actual = (Get-FileHash $JarPath -Algorithm SHA256).Hash.ToLowerInvariant()
if ($actual -ne $JarSha256) {
    Remove-Item $JarPath -Force
    throw "Checksum mismatch for $JarPath (expected $JarSha256, got $actual). The file was deleted."
}

# --- 3. Clean output ---------------------------------------------------------
if (Test-Path $OutputDir) {
    Write-Host "Removing previous output in $OutputDir"
    Remove-Item $OutputDir -Recurse -Force
}
New-Item -ItemType Directory -Path $OutputDir | Out-Null

# --- 4. Run Synthea ----------------------------------------------------------
$syntheaArgs = @(
    '-jar', $JarPath,
    '-p', $Population,
    '-s', $Seed,
    '-cs', $ClinicianSeed,
    '-r', $ReferenceDate,
    '-a', $AgeRange,
    '-k', $KeepModule,
    '--exporter.baseDirectory', ($OutputDir + '\'),
    '--exporter.years_of_history', $YearsOfHistory,
    '--exporter.fhir.export', 'true',
    '--exporter.fhir.transaction_bundle', 'true',
    '--exporter.fhir.excluded_resources', $ExcludedResources,
    '--exporter.hospital.fhir.export', 'true',
    '--exporter.practitioner.fhir.export', 'true',
    '--exporter.csv.export', 'false',
    '--generate.only_alive_patients', 'false',
    $State
)

Write-Host "Running Synthea: population=$Population seed=$Seed referenceDate=$ReferenceDate ages=$AgeRange years=$YearsOfHistory"
$sw = [Diagnostics.Stopwatch]::StartNew()
& java @syntheaArgs
if ($LASTEXITCODE -ne 0) { throw "Synthea failed with exit code $LASTEXITCODE" }
$sw.Stop()

# --- 5. Summary --------------------------------------------------------------
$fhirDir = Join-Path $OutputDir 'fhir'
$files = Get-ChildItem $fhirDir -Filter *.json
$infra = $files | Where-Object { $_.Name -like 'hospitalInformation*' -or $_.Name -like 'practitionerInformation*' }
$sizeMb = [math]::Round(($files | Measure-Object Length -Sum).Sum / 1MB, 1)

Write-Host ''
Write-Host "Done in $([math]::Round($sw.Elapsed.TotalMinutes, 1)) min"
Write-Host "  Output:          $fhirDir"
Write-Host "  Patient bundles: $($files.Count - $infra.Count)"
Write-Host "  Infra bundles:   $($infra.Count) (organizations, practitioners)"
Write-Host "  Total size:      $sizeMb MB"
