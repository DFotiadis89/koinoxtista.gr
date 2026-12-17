#requires -Version 7.4
param([switch]$StockCatalog)
$ErrorActionPreference = 'Stop'
Import-Module Microsoft.PowerShell.Utility
$base = '/api/communities/'

function Assert-LocalCheck($Condition, $Description) {
    if (!$Condition) { throw $Description }
    Write-Host "OK $Description"
}

function Invoke-LocalApi($Session, $Path, $Data = $null, $Status = 200) {
    $options = @{
        Uri = "http://127.0.0.1:5080$Path"
        WebSession = $Session
        NoProxy = $true
        MaximumRedirection = 0
        SkipHttpErrorCheck = $true
        TimeoutSec = 15
    }
    if ($null -ne $Data) {
        $options.Method = 'POST'
        $options.Headers = @{ 'X-Koinoxtista' = '1' }
        $options.ContentType = 'application/json; charset=utf-8'
        $options.Body = ConvertTo-Json $Data -Compress
    }
    $response = Invoke-WebRequest @options
    if ($response.StatusCode -ne $Status) {
        throw "$Path returned $($response.StatusCode), expected $Status"
    }
    if ($Status -ne 200) { return }
    if ($Path.EndsWith('.ods')) { return ,$response.Content }
    $response.Content | ConvertFrom-Json
}

function New-LocalAccount {
    $session = [Microsoft.PowerShell.Commands.WebRequestSession]::new()
    $credentials = @{ login = "test-$([guid]::NewGuid())"; password = [guid]::NewGuid().ToString() }
    Invoke-LocalApi $session /api/register $credentials 204
    Invoke-LocalApi $session /api/login $credentials 204
    return $session
}

function New-LocalCommunity($Name) {
    $id = (Invoke-LocalApi $owner $base @{ action = 'create'; name = $Name }).id
    $path = "$base$id"
    $null = Invoke-LocalApi $owner $path @{ action = 'unit'; name = '001'; shares = 600 }
    $null = Invoke-LocalApi $owner $path @{ action = 'unit'; name = '002'; shares = 400 }
    return $path
}

function Join-LocalUnit($Session, $Unit) {
    $token = (Invoke-LocalApi $owner $first @{ action = 'invite'; unit = $Unit }).token
    $join = @{ action = 'join'; name = $token }
    $null = Invoke-LocalApi $Session "$first/join" $join
    Invoke-LocalApi $Session "$first/join" $join 403
}

function Test-LocalExport($Session, $Expected) {
    $bytes = Invoke-LocalApi $Session "$first/ledger.ods"
    $zip = [IO.Compression.ZipArchive]::new([IO.MemoryStream]::new($bytes))
    try {
        $xml = [xml]::new()
        $xml.Load($zip.GetEntry('content.xml').Open())
        $rows = foreach ($row in $xml.SelectNodes("//*[local-name()='table-row']") | Select-Object -Skip 1) {
            $cells = $row.ChildNodes
            $value = $cells[3].GetAttribute('value', 'urn:oasis:names:tc:opendocument:xmlns:office:1.0')
            "$($cells[1].InnerText) $($cells[2].InnerText) $value"
        }
        Assert-LocalCheck (($rows -join ',') -ceq $Expected) "ODS $Expected"
    } finally { $zip.Dispose() }
}

$owner = New-LocalAccount
$member = New-LocalAccount
$first = New-LocalCommunity 'Ακτή'
$second = New-LocalCommunity 'Δεύτερη'
$one, $two = (Invoke-LocalApi $owner $first).units.id
Join-LocalUnit $owner $one
Join-LocalUnit $member $two
$null = Invoke-LocalApi $owner $first @{ action = 'open'; name = 'Στέγη' }
$null = Invoke-LocalApi $member $first @{ action = 'open'; name = 'Είσοδος'; unit = $two }
$polls = (Invoke-LocalApi $owner $first).proposals
Assert-LocalCheck ($polls.Count -eq 2 -and $polls[0].source -eq $two -and !$polls[1].source) 'Both directions'
Join-LocalUnit $owner $two
foreach ($poll in $polls) {
    $vote = @{ action = 'vote'; proposal = $poll.id; unit = $two; yes = $true }
    Invoke-LocalApi $owner $first $vote 403
    Invoke-LocalApi $owner $second $vote 400
    $null = Invoke-LocalApi $member $first $vote
    $null = Invoke-LocalApi $member $first $vote
    $null = Invoke-LocalApi $owner $first @{ action = 'close'; proposal = $poll.id }
    Invoke-LocalApi $member $first $vote 409
}
foreach ($poll in (Invoke-LocalApi $owner $first).proposals) {
    Assert-LocalCheck ($poll.closed -and $poll.yes -eq 1 -and $poll.outcome -eq 'Εγκρίθηκε') $poll.title
}

$charge = @{ action = 'expense'; name = 'Ρεύμα'; cents = 1001; request = [guid]::NewGuid() }
$null = Invoke-LocalApi $owner $first $charge
Assert-LocalCheck (Invoke-LocalApi $owner $first $charge).replay 'Expense retry'
$charge.cents = 1000
Invoke-LocalApi $owner $first $charge 409
$payment = @{ action = 'payment'; name = 'Εξόφληση'; unit = $two; cents = 400; request = [guid]::NewGuid() }
$null = Invoke-LocalApi $owner $first $payment
Assert-LocalCheck (((Invoke-LocalApi $owner $first).entries.cents -join ',') -eq '601,400,-400') 'Owner ledger'
Assert-LocalCheck (((Invoke-LocalApi $member $first).entries.cents -join ',') -eq '400,-400') 'Member ledger'
Test-LocalExport $owner '001 Ρεύμα 6.01,002 Ρεύμα 4.00,002 Εξόφληση -4.00'
Test-LocalExport $member '002 Ρεύμα 4.00,002 Εξόφληση -4.00'

Invoke-LocalApi $member $second -Status 404
Invoke-LocalApi $member $second $payment 404
Invoke-LocalApi $member "$second/ledger.ods" -Status 404
$other = Invoke-LocalApi $owner $second
Assert-LocalCheck (!$other.proposals.Count -and !$other.entries.Count) 'Community isolation'

if (!$StockCatalog) { return }
# Exercise the stock supplier / maintenance schema in a disposable database.
$catalog = Invoke-LocalApi $owner "$first/catalog"
$version = $catalog.spec.version
Invoke-LocalApi $member "$first/catalog" -Status 403
$supplier = @{ version = $version; values = @{ name = 'Συνεργείο Α' } }
Invoke-LocalApi $member "$first/catalog/suppliers" $supplier 403
$provider = Invoke-LocalApi $owner "$first/catalog/suppliers" $supplier
$job = @{ version = $version; values = @{
    title = 'Έλεγχος'; supplier = $provider.id; scheduled = '2027-01-20'; minutes = '45'
} }
Invoke-LocalApi $owner "$second/catalog/maintenance" $job 400
Invoke-LocalApi $member "$second/catalog" -Status 404
$job.values.minutes = 'wrong'
Invoke-LocalApi $owner "$first/catalog/maintenance" $job 400
$job.values.minutes = '45'
$job.version = $version + 1
Invoke-LocalApi $owner "$first/catalog/maintenance" $job 409
$job.version = $version
$record = Invoke-LocalApi $owner "$first/catalog/maintenance" $job
$after = Invoke-LocalApi $owner "$first/catalog"
Assert-LocalCheck ($after.rows.Count -eq 2 -and $record.values.supplier -eq $provider.id) 'Linked records'
Assert-LocalCheck ((Invoke-LocalApi $owner "$second/catalog").rows.Count -eq 0) 'Catalog isolation'
