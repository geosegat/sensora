# Sensora

Programa grátis para ver a temperatura do processador, da placa de vídeo e dos discos, e o hardware do seu PC, em uma tela só. Windows 10 e 11, 64 bits.

Site: [sensoraspec.netlify.app](https://sensoraspec.netlify.app/) · [Como ver a temperatura do PC](https://sensoraspec.netlify.app/temperatura-do-pc.html)

**[Baixar o instalador](https://github.com/geosegat/sensora/releases/latest/download/Sensora-win-Setup.exe)**

## Pastas

- `MonitorSensores/`: o app (C#, WPF, .NET 10).
- `installer/release.ps1`: gera o instalador e publica a versão no GitHub Releases (Velopack). Ex.: `.\installer\release.ps1 -Version 1.0.4 -Upload`.
- `site/`: a página de download (HTML estático, sem build). As versões ficam só em `site/versoes.js`: antes de publicar, coloque a nova no topo.

## Rodar a partir do código

```powershell
dotnet run --project MonitorSensores
```

O app pede permissão de administrador para ler os sensores.

## Contagem de uso

O app vem com uma contagem anônima ligada, explicada em [Privacidade](https://sensoraspec.netlify.app/privacidade.html). A cada 10 minutos ele envia: a versão, um código sorteado que muda cada vez que o app abre e se é o primeiro uso do dia e do mês. Não envia nome, hardware nem temperaturas, e o IP não é gravado pelo Sensora (o Netlify, que hospeda o site, vê o IP da conexão, como em qualquer site). Dá para desligar em Opções. O código está em `MonitorSensores/UsageCounter.cs` e `netlify/`.

Os números aparecem em `/painel.html`, com a senha da variável de ambiente `PAINEL_SENHA` do Netlify. Testes: `npm test`.

Ícones: Fugue Icons, de Yusuke Kamiyamane (CC BY 3.0) · ícone do Windows por Kyo-Tux · sensores via LibreHardwareMonitor e PawnIO.

## Licença

Código sob a [licença MIT](LICENSE). Contribuições são bem-vindas: faça um fork e abra um pull request. Os ícones mantêm as licenças deles (veja `installer/THIRD-PARTY.txt`).
