Get-CimInstance Win32_Process -Filter "Name='dotnet.exe'" | Where-Object { $_.CommandLine -like '*run*5162*' } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force }
