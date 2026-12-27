# Windows PowerShell 5.1+ on Windows. Close Orbit before running this script.
# Copies the encrypted catalog only. No browser data, restore, uploads or profile access.
[CmdletBinding()]
param()

function Assert-OrbitLocalFolder {
    param([string]$Path)
    $folder = [IO.DirectoryInfo]::new($Path)
    if (-not $folder.Exists -or $folder.FullName.StartsWith('\\') -or
        [IO.DriveInfo]::new($folder.Root.FullName).DriveType -ne [IO.DriveType]::Fixed) {
        throw 'Для копии нужна локальная папка на постоянном диске.'
    }
    while ($null -ne $folder) {
        if (([IO.File]::GetAttributes($folder.FullName) -band [IO.FileAttributes]::ReparsePoint) -ne 0) {
            throw 'Путь содержит ссылку или точку подключения. Копирование отменено.'
        }
        $folder = $folder.Parent
    }
}

function Test-OrbitCatalogCopy {
    param([IO.Stream]$Source, [IO.Stream]$Copy)
    if ($Source.Length -eq 0 -or $Source.Length -ne $Copy.Length) { return $false }
    $Source.Position = 0
    $Copy.Position = 0
    $left = [IO.BinaryReader]::new($Source, [Text.Encoding]::UTF8, $true)
    $right = [IO.BinaryReader]::new($Copy, [Text.Encoding]::UTF8, $true)
    try {
        $compare = [Collections.StructuralComparisons]::StructuralEqualityComparer
        while ($Source.Position -lt $Source.Length) {
            $a = $left.ReadBytes(65536)
            $b = $right.ReadBytes(65536)
            if ($a.Length -eq 0 -or -not $compare.Equals($a, $b)) { return $false }
        }
        return $Copy.Position -eq $Copy.Length
    } finally {
        $left.Dispose()
        $right.Dispose()
    }
}

function New-OrbitCatalogBackup {
    param([string]$LocalFolder, [string]$MutexName)
    $ErrorActionPreference = 'Stop'
    if ([string]::IsNullOrWhiteSpace($LocalFolder) -or -not [IO.Path]::IsPathRooted($LocalFolder) -or
        [string]::IsNullOrWhiteSpace($MutexName)) { throw 'Папка локальных данных недоступна.' }

    # Same per-session startup guard as both desktop executables. No process enumeration.
    $created = $false
    $guard = [Threading.Mutex]::new($true, $MutexName, [ref]$created)
    try {
        if (-not $created) { throw 'Закройте Orbit и повторите копирование.' }
        Assert-OrbitLocalFolder $LocalFolder
        $data = [IO.Path]::Combine($LocalFolder, 'OrbitRoblox')
        $path = [IO.Path]::Combine($data, 'catalog.dat')
        if (-not [IO.File]::Exists($path)) { throw 'Файл catalog.dat не найден или недоступен. Копия не создана.' }
        Assert-OrbitLocalFolder $data
        if (([IO.File]::GetAttributes($path) -band [IO.FileAttributes]::ReparsePoint) -ne 0) {
            throw 'Файл каталога является ссылкой. Копирование отменено.'
        }
        $source = [IO.File]::Open($path, [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]::Read)
        try {
            if ($source.Length -eq 0) { throw 'Файл catalog.dat пуст. Копия не создана.' }
            $archive = [IO.Path]::Combine($LocalFolder, 'OrbitCatalogBackups')
            [void][IO.Directory]::CreateDirectory($archive)
            Assert-OrbitLocalFolder $archive
            $when = [DateTime]::Now.ToString('yyyy-MM-dd_HH-mm-ss', [Globalization.CultureInfo]::InvariantCulture)
            $label = 'Orbit_' + $when + '_' + [guid]::NewGuid().ToString('N')
            $folder = [IO.Path]::Combine($archive, $label)
            if ([IO.Directory]::Exists($folder)) { throw 'Папка копии уже существует. Повторите копирование.' }
            [void][IO.Directory]::CreateDirectory($folder)
            Assert-OrbitLocalFolder $folder
            $final = [IO.Path]::Combine($folder, 'catalog.dat')
            $staged = $final + '.incomplete'
            $output = [IO.File]::Open($staged, [IO.FileMode]::CreateNew, [IO.FileAccess]::ReadWrite, [IO.FileShare]::None)
            try {
                $source.CopyTo($output)
                $output.Flush($true)
                if (-not (Test-OrbitCatalogCopy $source $output)) {
                    throw 'Побайтная проверка не пройдена. Не используйте незавершённую копию.'
                }
            } finally { $output.Dispose() }
            # Same-directory move with no overwrite. A failed transfer never publishes a final file.
            [IO.File]::Move($staged, $final)
            return $final
        } finally { $source.Dispose() }
    } finally {
        if ($created) { $guard.ReleaseMutex() }
        $guard.Dispose()
    }
}

# Dot sourcing imports only the functions for the offline test.
if ($MyInvocation.InvocationName -eq '.') { return }
$ErrorActionPreference = 'Stop'
$local = [Environment]::GetFolderPath([Environment+SpecialFolder]::LocalApplicationData)
$backup = New-OrbitCatalogBackup $local 'OrbitRobloxWindow'
Write-Output 'Копия catalog.dat проверена побайтно. Данные входа браузера в неё не входят.'
Write-Output 'Храните файл у себя. Для чтения нужна та же учётная запись Windows.'
Write-Output $backup
