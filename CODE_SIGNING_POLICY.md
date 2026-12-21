# Política de assinatura de código

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org).

(Assinatura de código gratuita fornecida pelo SignPath.io, com certificado da SignPath Foundation.)

## O que é assinado

- `Sensora.exe`, o app.
- `Sensora-win-Setup.exe`, o instalador.

Os dois são gerados pelo GitHub Actions ([`.github/workflows/release.yml`](.github/workflows/release.yml)) a partir do código deste repositório, e só versões publicadas no [GitHub Releases](https://github.com/geosegat/sensora/releases) são assinadas.

O instalador também leva o `PawnIO_setup.exe`, o instalador oficial do driver [PawnIO](https://github.com/namazso/PawnIO.Setup). Ele já vem assinado pelo autor e não é assinado de novo pelo projeto.

## Equipe

- Autores e revisores: [geosegat](https://github.com/geosegat)
- Aprovadores das assinaturas: [geosegat](https://github.com/geosegat)

## Privacidade

O Sensora não envia nenhuma informação sobre o computador nem sobre quem o usa. Ele só acessa a rede nestes casos:

- **Atualizações:** consulta o [GitHub Releases](https://github.com/geosegat/sensora/releases) deste projeto para saber se há uma versão nova, e baixa a versão quando há.
- **Teste de velocidade:** quando o usuário inicia o teste, baixa e envia dados de teste para `speed.cloudflare.com`.
- **Instalação do PawnIO:** o instalador do PawnIO vai junto do app e roda no próprio computador, sem baixar nada.
