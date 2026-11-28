# Instalação dos recursos

`Lumen Santé - Resources.oiv` é o instalador geral: hospitais Central Los Santos e St Fiacre, jalecos, site no Eyefind e recursos do celular. Abra Tools → Package Installer no OpenIV e instale na pasta mods, com o GTA fechado. A DLL e as doenças continuam sendo instaladas separadamente.

## Gerar

Execute `./Build-ResourcesPackage.ps1`. As fontes ficam em `Packages/Resources` (manifesto e conteúdo do pacote anterior) e `Packages/Maps/Hospital-Legacy/dlc.rpf` (mapa validado). O script verifica as referências e compara o SHA-256 de todas as entradas antes de substituir o OIV geral.

Parâmetros: `-SourceDirectory`, `-HospitalDlcPath` e `-OutputPath`. Atualizações do site, celular e jalecos devem ser copiadas para os arquivos correspondentes de `Packages/Resources/content` antes de gerar novamente.

O St Fiacre mantém o fix validado: overlay=true, disabled=true e persistent=true nos dois RPF_FILE. Consulte `Skills/lumen-sante-dlc-maps/SKILL.md` para outros mapas. O pacote combinado ainda requer teste no jogo.
Para regenerar o site e o celular a partir dos filmes locais do jogo, consulte [o computador Eyefind](../milestones/ideas/computador-eyefind.md). Para atualizar os jalecos, consulte [a instalação do jaleco](instalacao-jaleco.md).
