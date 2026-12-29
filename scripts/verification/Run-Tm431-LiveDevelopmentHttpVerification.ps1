#Requires -Version 5.1
<#
.SYNOPSIS
  TM4.3.1 — Owner-run live Development HTTP Identity verification (LibravoxenDb).

.DESCRIPTION
  Read-only SQL identity checks before/after; HTTP login against a running Development API.
  Does not reset passwords, create users, run migrations, or modify QA.
  Run from an interactive Windows PowerShell window (not Cursor redirected stdin).

.NOTES
  Start the API first:
    cd D:\Kendi Projelerim\Libravoxen
    dotnet run --project src/Libravoxen.Api --launch-profile http
#>
[CmdletBinding()]
param(
    [string] $BaseUrl = 'http://localhost:5252',
    [string] $SqlServerInstance = '.\SQLEXPRESS',
    [string] $DevelopmentCatalog = 'LibravoxenDb'
)

$ErrorActionPreference = 'Stop'

# Expected Development accounts (TM3 / TM4)
$AdminEmail = 'm11-verify@libravoxen.local'
$LibrarianEmail = 'm11-lib-b9555deb@libravoxen.local'
$AdminGuid = [Guid]::Parse('51F15663-3FE3-4F65-AB85-A2028EF994A3')
$LibrarianGuid = [Guid]::Parse('A8D4EEC9-1BB4-402B-AA32-5F6A6EE848FF')

function Write-Step {
    param([string] $Message)
    Write-Host $Message
}

function ConvertFrom-SecureStringPlain {
    param([Security.SecureString] $Secure)
    $bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($Secure)
    try {
        return [Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr)
    }
    finally {
        [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr)
    }
}

function Get-IdentitySnapshot {
  $cs = "Server=$SqlServerInstance;Database=$DevelopmentCatalog;Trusted_Connection=True;TrustServerCertificate=True"
  $conn = New-Object System.Data.SqlClient.SqlConnection($cs)
  $conn.Open()
  try {
    $users = New-Object System.Collections.Generic.List[object]
    $cmd = $conn.CreateCommand()
    $cmd.CommandText = @"
SELECT CAST(u.Id AS nvarchar(36)) AS Id,
       u.Email,
       CAST(u.IsActive AS int) AS IsActive,
       r.Name AS RoleName,
       u.PasswordHash,
       u.SecurityStamp,
       u.ConcurrencyStamp
FROM dbo.AspNetUsers u
LEFT JOIN dbo.AspNetUserRoles ur ON u.Id = ur.UserId
LEFT JOIN dbo.AspNetRoles r ON ur.RoleId = r.Id
ORDER BY u.Email, r.Name
"@
    $reader = $cmd.ExecuteReader()
    while ($reader.Read()) {
      $users.Add([PSCustomObject]@{
          Id                 = $reader['Id']
          Email              = $reader['Email']
          IsActive           = [int]$reader['IsActive']
          RoleName           = if ($reader['RoleName'] -is [DBNull]) { $null } else { $reader['RoleName'] }
          PasswordHash       = if ($reader['PasswordHash'] -is [DBNull]) { '' } else { [string]$reader['PasswordHash'] }
          SecurityStamp      = if ($reader['SecurityStamp'] -is [DBNull]) { '' } else { [string]$reader['SecurityStamp'] }
          ConcurrencyStamp   = if ($reader['ConcurrencyStamp'] -is [DBNull]) { '' } else { [string]$reader['ConcurrencyStamp'] }
        })
    }
    $reader.Close()

    $cmd.CommandText = @"
SELECT COUNT(*) FROM dbo.AspNetUsers u
INNER JOIN dbo.AspNetUserRoles ur ON u.Id = ur.UserId
INNER JOIN dbo.AspNetRoles r ON ur.RoleId = r.Id
WHERE r.Name = N'Admin' AND u.IsActive = 1
"@
    $activeAdmin = [int]$cmd.ExecuteScalar()

    $cmd.CommandText = @"
SELECT COUNT(*) FROM dbo.AspNetUsers u
INNER JOIN dbo.AspNetUserRoles ur ON u.Id = ur.UserId
INNER JOIN dbo.AspNetRoles r ON ur.RoleId = r.Id
WHERE r.Name = N'Librarian' AND u.IsActive = 1
"@
    $activeLibrarian = [int]$cmd.ExecuteScalar()

    $cmd.CommandText = 'SELECT COUNT(*) FROM dbo.AspNetUsers'
    $userCount = [int]$cmd.ExecuteScalar()

    return [PSCustomObject]@{
      Users             = $users
      UserCount         = $userCount
      ActiveAdminCount  = $activeAdmin
      ActiveLibrarianCount = $activeLibrarian
    }
  }
  finally {
    $conn.Close()
  }
}

function Compare-IdentitySnapshots {
    param($Before, $After)
    if ($Before.UserCount -ne $After.UserCount) { return $false, 'AspNetUsers row count changed' }
    if ($Before.ActiveAdminCount -ne $After.ActiveAdminCount) { return $false, 'Active Admin count changed' }
    if ($Before.ActiveLibrarianCount -ne $After.ActiveLibrarianCount) { return $false, 'Active Librarian count changed' }
    if ($Before.Users.Count -ne $After.Users.Count) { return $false, 'User-role row count changed' }

    for ($i = 0; $i -lt $Before.Users.Count; $i++) {
        $a = $Before.Users[$i]
        $b = $After.Users[$i]
        if ($a.Id -ne $b.Id -or $a.Email -ne $b.Email -or $a.IsActive -ne $b.IsActive -or $a.RoleName -ne $b.RoleName) {
            return $false, "Identity field changed for $($a.Email)"
        }
        if ($a.PasswordHash -ne $b.PasswordHash -or $a.SecurityStamp -ne $b.SecurityStamp -or $a.ConcurrencyStamp -ne $b.ConcurrencyStamp) {
            return $false, "Credential stamp changed for $($a.Email) (unexpected mutation)"
        }
    }
    return $true, ''
}

function Assert-ApiReachable {
    param([string] $Url)
    foreach ($path in @('/health/live', '/health/ready')) {
        $uri = "$Url$path"
        $resp = Invoke-WebRequest -Uri $uri -Method Get -UseBasicParsing -TimeoutSec 15
        if ($resp.StatusCode -ne 200) {
            throw "Expected HTTP 200 from $uri but got $($resp.StatusCode)."
        }
        Write-Step "$path : $($resp.StatusCode) PASS"
    }
}

function Get-CsrfToken {
    param(
        [Microsoft.PowerShell.Commands.WebRequestSession] $Session,
        [string] $Url
    )
    $resp = Invoke-WebRequest -Uri "$Url/api/auth/csrf-token" -WebSession $Session -Method Get -UseBasicParsing
    if ($resp.StatusCode -ne 200) {
        throw "CSRF GET failed: $($resp.StatusCode)"
    }
    $json = $resp.Content | ConvertFrom-Json
    if ([string]::IsNullOrWhiteSpace($json.token)) {
        throw 'CSRF token missing in response.'
    }
    return $json.token
}

function Invoke-StaffLogin {
    param(
        [Microsoft.PowerShell.Commands.WebRequestSession] $Session,
        [string] $Url,
        [string] $Email,
        [string] $PlainPassword
    )
    $csrf = Get-CsrfToken -Session $Session -Url $Url
    $body = @{ email = $Email; password = $PlainPassword } | ConvertTo-Json -Compress
  $headers = @{ 'X-CSRF-TOKEN' = $csrf }
    $resp = Invoke-WebRequest -Uri "$Url/api/auth/login" -WebSession $Session -Method Post `
        -ContentType 'application/json' -Headers $headers -Body $body -UseBasicParsing
    return $resp
}

function Get-CurrentUser {
    param(
        [Microsoft.PowerShell.Commands.WebRequestSession] $Session,
        [string] $Url
    )
    $resp = Invoke-WebRequest -Uri "$Url/api/auth/me" -WebSession $Session -Method Get -UseBasicParsing
    return $resp
}

function Test-UserIdentity {
    param(
        $UserJson,
        [Guid] $ExpectedId,
        [string] $ExpectedRole
    )
    $idOk = ([Guid]$UserJson.id) -eq $ExpectedId
    $roleOk = @($UserJson.roles) -contains $ExpectedRole
    return $idOk, $roleOk
}

Write-Host '=== TM4.3.1 Live Development HTTP Identity Verification ==='
Write-Host "Target API: $BaseUrl (Development profile; provider SqlServer; catalog $DevelopmentCatalog on $SqlServerInstance)"
Write-Host 'This script does not write to the database, reset passwords, or modify QA.'
Write-Host ''

if ([Console]::IsInputRedirected) {
    Write-Error 'Stdin is redirected. Open a normal Windows PowerShell window and run this script interactively.'
    exit 3
}

Write-Step '--- Preflight: API health ---'
try {
    Assert-ApiReachable -Url $BaseUrl
}
catch {
    Write-Error @"
API is not reachable at $BaseUrl.
Start Development API in a separate window:
  cd D:\Kendi Projelerim\Libravoxen
  dotnet run --project src/Libravoxen.Api --launch-profile http
"@
    exit 4
}

Write-Step ''
Write-Step '--- Preflight: SQL identity snapshot (read-only) ---'
$before = Get-IdentitySnapshot
Write-Step "AspNetUsers count: $($before.UserCount) (expect 2)"
Write-Step "Active Admin: $($before.ActiveAdminCount) (expect 1)"
Write-Step "Active Librarian: $($before.ActiveLibrarianCount) (expect 1)"

if ($before.ActiveAdminCount -ne 1 -or $before.ActiveLibrarianCount -ne 1 -or $before.UserCount -ne 2) {
    Write-Error 'Unexpected identity counts on LibravoxenDb. Stop before HTTP login.'
    exit 2
}

$snapCs = "Server=$SqlServerInstance;Database=$DevelopmentCatalog;Trusted_Connection=True;TrustServerCertificate=True"
$snapConn = New-Object System.Data.SqlClient.SqlConnection($snapCs)
$snapConn.Open()
try {
    $migCmd = $snapConn.CreateCommand()
    $migCmd.CommandText = "SELECT COUNT(1) FROM dbo.__EFMigrationsHistory WHERE MigrationId LIKE '%InitialSqlServer%'"
    $sqlMig = [int]$migCmd.ExecuteScalar()
    Write-Step "SqlServer migration history on ${DevelopmentCatalog}: $(if ($sqlMig -ge 1) { 'PASS' } else { 'FAIL' })"
    if ($sqlMig -lt 1) {
        Write-Error "Database $DevelopmentCatalog does not appear to use the SqlServer migration chain."
        exit 2
    }
}
finally {
    $snapConn.Close()
}

$adminSecure = Read-Host 'Enter password for Development Admin (m11-verify@libravoxen.local)' -AsSecureString
$librarianSecure = Read-Host 'Enter password for Development Librarian (m11-lib-b9555deb@libravoxen.local)' -AsSecureString

$adminPassword = $null
$librarianPassword = $null
try {
    $adminPassword = ConvertFrom-SecureStringPlain -Secure $adminSecure
    $librarianPassword = ConvertFrom-SecureStringPlain -Secure $librarianSecure

    Write-Step ''
    Write-Step '--- HTTP Admin (separate session) ---'
    $adminSession = New-Object Microsoft.PowerShell.Commands.WebRequestSession
    $adminLogin = Invoke-StaffLogin -Session $adminSession -Url $BaseUrl -Email $AdminEmail -PlainPassword $adminPassword
    Write-Step "Admin POST /api/auth/login : $($adminLogin.StatusCode) $(if ($adminLogin.StatusCode -eq 200) { 'PASS' } else { 'FAIL' })"
    if ($adminLogin.StatusCode -ne 200) { exit 1 }

    $adminLoginUser = $adminLogin.Content | ConvertFrom-Json
    $idOk, $roleOk = Test-UserIdentity -UserJson $adminLoginUser -ExpectedId $AdminGuid -ExpectedRole 'Admin'
    Write-Step "Admin login GUID: $(if ($idOk) { 'PASS' } else { 'FAIL' }) Role: $(if ($roleOk) { 'PASS' } else { 'FAIL' })"
    if (-not ($idOk -and $roleOk)) { exit 1 }

    $adminMe = Get-CurrentUser -Session $adminSession -Url $BaseUrl
    Write-Step "Admin GET /api/auth/me : $($adminMe.StatusCode) $(if ($adminMe.StatusCode -eq 200) { 'PASS' } else { 'FAIL' })"
    if ($adminMe.StatusCode -ne 200) { exit 1 }
    $adminMeUser = $adminMe.Content | ConvertFrom-Json
    $idOk, $roleOk = Test-UserIdentity -UserJson $adminMeUser -ExpectedId $AdminGuid -ExpectedRole 'Admin'
    Write-Step "Admin /me GUID: $(if ($idOk) { 'PASS' } else { 'FAIL' }) Role: $(if ($roleOk) { 'PASS' } else { 'FAIL' })"
    if (-not ($idOk -and $roleOk)) { exit 1 }

    $adminUsers = Invoke-WebRequest -Uri "$BaseUrl/api/users?page=1&pageSize=20" -WebSession $adminSession -Method Get -UseBasicParsing
    Write-Step "Admin GET /api/users : $($adminUsers.StatusCode) $(if ($adminUsers.StatusCode -eq 200) { 'PASS' } else { 'FAIL' })"
    if ($adminUsers.StatusCode -ne 200) { exit 1 }

    Write-Step ''
    Write-Step '--- HTTP Librarian (separate session) ---'
    $libSession = New-Object Microsoft.PowerShell.Commands.WebRequestSession
    $libLogin = Invoke-StaffLogin -Session $libSession -Url $BaseUrl -Email $LibrarianEmail -PlainPassword $librarianPassword
    Write-Step "Librarian POST /api/auth/login : $($libLogin.StatusCode) $(if ($libLogin.StatusCode -eq 200) { 'PASS' } else { 'FAIL' })"
    if ($libLogin.StatusCode -ne 200) { exit 1 }

    $libLoginUser = $libLogin.Content | ConvertFrom-Json
    $idOk, $roleOk = Test-UserIdentity -UserJson $libLoginUser -ExpectedId $LibrarianGuid -ExpectedRole 'Librarian'
    Write-Step "Librarian login GUID: $(if ($idOk) { 'PASS' } else { 'FAIL' }) Role: $(if ($roleOk) { 'PASS' } else { 'FAIL' })"
    if (-not ($idOk -and $roleOk)) { exit 1 }

    $libMe = Get-CurrentUser -Session $libSession -Url $BaseUrl
    Write-Step "Librarian GET /api/auth/me : $($libMe.StatusCode) $(if ($libMe.StatusCode -eq 200) { 'PASS' } else { 'FAIL' })"
    if ($libMe.StatusCode -ne 200) { exit 1 }
    $libMeUser = $libMe.Content | ConvertFrom-Json
    $idOk, $roleOk = Test-UserIdentity -UserJson $libMeUser -ExpectedId $LibrarianGuid -ExpectedRole 'Librarian'
    Write-Step "Librarian /me GUID: $(if ($idOk) { 'PASS' } else { 'FAIL' }) Role: $(if ($roleOk) { 'PASS' } else { 'FAIL' })"
    if (-not ($idOk -and $roleOk)) { exit 1 }

    $libAuthors = Invoke-WebRequest -Uri "$BaseUrl/api/authors?page=1&pageSize=20" -WebSession $libSession -Method Get -UseBasicParsing
    Write-Step "Librarian GET /api/authors : $($libAuthors.StatusCode) $(if ($libAuthors.StatusCode -eq 200) { 'PASS' } else { 'FAIL' })"
    if ($libAuthors.StatusCode -ne 200) { exit 1 }

    try {
        $libUsersDenied = Invoke-WebRequest -Uri "$BaseUrl/api/users?page=1&pageSize=20" -WebSession $libSession -Method Get -UseBasicParsing
        Write-Step "Librarian GET /api/users : $($libUsersDenied.StatusCode) FAIL (expected 403)"
        exit 1
    }
    catch {
        $status = $_.Exception.Response.StatusCode.value__
        $denyOk = ($status -eq 403)
        Write-Step "Librarian GET /api/users : $status $(if ($denyOk) { 'PASS' } else { 'FAIL' })"
        if (-not $denyOk) { exit 1 }
    }
}
finally {
    if ($adminPassword) { $adminPassword = $null }
    if ($librarianPassword) { $librarianPassword = $null }
    $adminSecure.Dispose()
    $librarianSecure.Dispose()
    [GC]::Collect()
}

Write-Step ''
Write-Step '--- Post-HTTP SQL identity preservation (read-only) ---'
$after = Get-IdentitySnapshot
$same, $reason = Compare-IdentitySnapshots -Before $before -After $after
Write-Step "Identity preservation: $(if ($same) { 'PASS' } else { "FAIL ($reason)" })"
if (-not $same) { exit 2 }

Write-Host ''
Write-Host 'TM4.3.1 live HTTP verification: ALL CHECKS PASS'
Write-Host 'Exit code: 0'
exit 0