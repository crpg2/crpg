# Lists the running game servers among the given names. With a command, runs it in each one and returns their status, that
# is empty if they don't answer. An empty command only returns the status.
param(
    [Parameter(Mandatory)][string]$ServerPath,
    [Parameter(Mandatory)][string]$InstancePrefix,
    [Parameter(Mandatory)][string[]]$Names,
    [string]$Command,
    [int]$TimeoutSeconds = 5
)

function Invoke-Pipe([string]$Instance) {
    $pipe = [IO.Pipes.NamedPipeClientStream]::new(".", "crpg-$Instance", [IO.Pipes.PipeDirection]::InOut,
        [IO.Pipes.PipeOptions]::Asynchronous)
    try {
        $pipe.Connect($TimeoutSeconds * 1000)
        $writer = [IO.StreamWriter]::new($pipe)
        $writer.WriteLine($Command)
        $writer.Flush()
        $answer = [IO.StreamReader]::new($pipe).ReadLineAsync()
        if ($answer.Wait($TimeoutSeconds * 1000) -and $answer.Result) {
            return $answer.Result | ConvertFrom-Json
        }
    } catch {
        Write-Verbose "$Instance doesn't answer: $_"
    } finally {
        $pipe.Dispose()
    }
}

if (Test-Path Variable:Ansible) {
    $Ansible.Changed = $false
}

$hasCommand = $PSBoundParameters.ContainsKey("Command")
$processes = @(Get-CimInstance Win32_Process -Filter "Name = 'DedicatedCustomServer.Starter.exe'" |
    Where-Object { $_.ExecutablePath -and $_.ExecutablePath.StartsWith("$ServerPath\", [StringComparison]::OrdinalIgnoreCase) })
foreach ($name in $Names) {
    foreach ($process in $processes | Where-Object { $_.CommandLine -like "*\cRPG\$name.txt*" }) {
        $status = if ($hasCommand) { Invoke-Pipe "$InstancePrefix$name" }
        [pscustomobject]@{
            name = $name
            processId = $process.ProcessId
            version = $status.version
            scene = $status.scene
            players = $status.players
            closing = [bool]$status.closing
        }
    }
}
