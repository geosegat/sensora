# Sensora

Hardware e temperaturas do seu PC, em uma tela só. Windows 10 e 11, 64 bits, grátis.

**[Baixar o instalador](https://github.com/geosegat/sensora/releases/latest/download/Sensora-win-Setup.exe)**

## Pastas

- `MonitorSensores/`: o app (C#, WPF, .NET 10).
- `.github/workflows/release.yml`: gera e publica a versão no GitHub Releases quando uma tag `v*` é enviada. Ex.: `git tag v1.4.6` e `git push origin v1.4.6`.
- `installer/release.ps1`: o mesmo, rodando no próprio PC (Velopack). Ex.: `.\installer\release.ps1 -Version 1.0.4 -Upload`.
- `site/`: a página de download (HTML estático, sem build).

## Rodar a partir do código

```powershell
dotnet run --project MonitorSensores
```

O app pede permissão de administrador para ler os sensores.

Ícones: Fugue Icons, de Yusuke Kamiyamane (CC BY 3.0) · ícone do Windows por Kyo-Tux · sensores via LibreHardwareMonitor e PawnIO.

## Licença

Código sob a [licença MIT](LICENSE). Assinatura de código: veja a [política de assinatura](CODE_SIGNING_POLICY.md). Contribuições são bem-vindas: faça um fork e abra um pull request. Os ícones mantêm as licenças deles (veja `installer/THIRD-PARTY.txt`).
