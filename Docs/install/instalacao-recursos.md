# Instalação dos recursos

`Lumen Santé - Resources.oiv` é o instalador geral: hospitais Central Los Santos e St Fiacre, jalecos, site no Eyefind e recursos do celular. Abra Tools → Package Installer no OpenIV e instale na pasta mods, com o GTA fechado. A DLL e as doenças continuam sendo instaladas separadamente.

`NP Hospital 4.0 - Legacy.oiv` instala o mapa NP Hospital como alternativa. Ele ocupa o mesmo prédio do hospital incluído no OIV geral; instale apenas um dos dois mapas por vez. O instalador separado não remove o outro DLC automaticamente.

## Gerar

Execute `./Build-ResourcesPackage.ps1` para o OIV geral. As fontes ficam em `Packages/Resources` (manifesto e conteúdo do pacote anterior) e `Packages/Maps/Hospital-Legacy/dlc.rpf` (mapa validado). O script verifica as referências e compara o SHA-256 de todas as entradas antes de substituir o OIV geral.

Para gerar o instalador alternativo, use `./Build-NpHospitalPackage.ps1`. O DLC é criado por `Build-NpHospitalDlc.ps1 -StreamDirectory <pasta-stream-do-resource>`; em seguida o pacote independente é montado a partir de `Packages/Maps/NP-Hospital-Legacy/dlc.rpf`.

Parâmetros do OIV geral: `-SourceDirectory`, `-HospitalDlcPath` e `-OutputPath`. Atualizações do site, celular e jalecos devem ser copiadas para os arquivos correspondentes de `Packages/Resources/content` antes de gerar novamente.

O St Fiacre mantém o fix validado: overlay=true, disabled=true e persistent=true nos dois RPF_FILE. Consulte `Skills/lumen-sante-dlc-maps/SKILL.md` para outros mapas. O pacote combinado ainda requer teste no jogo.
Para regenerar o site e o celular a partir dos filmes locais do jogo, consulte [o computador Eyefind](../milestones/ideas/computador-eyefind.md). Para atualizar os jalecos, consulte [a instalação do jaleco](instalacao-jaleco.md).
