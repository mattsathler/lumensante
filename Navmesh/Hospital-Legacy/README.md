# Navmesh do Hospital-Legacy

Branch: `feature/hospital-legacy-map`. Fonte do mapa: `Packages/Maps/Hospital-Legacy/dlc.rpf`, SHA-256 `2f44eae6d5246fdc3bf910bec8c32df191af5acad00cfb91d66c03aa71e9b611`. A geometria usa `id1_h_shell_*`, sem reaproveitar os experimentos `gn_medic_*` de outro hospital.

## Referência e geração

`Tools/Navmesh/Export-HospitalLegacyReference.ps1` extrai as colisões e os metadados originais para XML do CodeWalker. `hospital_legacy_reference.blend` contém as colisões dos dois pisos posicionadas pelos respectivos MLOs; `hospital_legacy_merged_cell.blend` inclui uma importação para inspeção da célula YNV gerada. `hospital_legacy_ground_floor_portals_probe.blend` mostra as quatro pontes experimentais do piso térreo sobre essa cena. As cenas são referências de trabalho; nenhuma foi instalada no GTA.

O tile vanilla é `navmesh[141][87].ynv`, AreaID 2947, da instalação GTA V Legacy, em `x64f.rpf:levels/gta5/navmeshes2.rpf`. Tem 3064 polígonos, 18 portais, 1086 pontos e 231 arestas externas ligadas a outras células. A geração adiciona polígonos ao tile, preservando essas ligações. Os binários de origem foram extraídos do DLC original para `lumen-sante/obj/Navmesh/Hospital-Legacy/native/x64/levels/gta5/`, e o tile para `source/vanilla_navmesh_141_87.ynv`. Essas saídas são temporárias e ignoradas pelo Git.

Com `rage-cli` v0.29.0 em `Dependencies/rage-cli/rage.exe`, execute:

```powershell
& Tools/Navmesh/Build-HospitalLegacyFloors.ps1 `
  -VanillaYnv lumen-sante/obj/Navmesh/Hospital-Legacy/source/vanilla_navmesh_141_87.ynv `
  -NativeDirectory lumen-sante/obj/Navmesh/Hospital-Legacy/native/x64/levels/gta5 `
  -GtaExe 'E:/SteamLibrary/steamapps/common/Grand Theft Auto V/GTA5.exe' `
  -OutputDirectory lumen-sante/obj/Navmesh/Hospital-Legacy/rebuild
```

O primeiro piso usa `--floor-z 34.03`, o segundo `--floor-z 38.5`, com as colisões, YMAPs, YTYPs e props do jogo. O resultado reproduzível tem 3962 polígonos: 544 novos no piso 1 e 354 no piso 2. A execução do script gerou o mesmo SHA-256 do experimento inicial: `BC8269B96A6778F685C41B90094F703F3B9BD9CEC8CD5A5AECB14D89D6D82074`. Os logs ficam no diretório de saída.

## Ligações experimentais do piso térreo

`Tools/Navmesh/Connect-HospitalLegacyGroundFloor.ps1` insere quatro quadriláteros em `z≈34.03`: rua ↔ faixa da entrada leste, faixa ↔ recepção principal, `cor2` ↔ `cor3` pelo portal MLO 19 e `recept1` ↔ `corlifts` pelo portal MLO 14. O script exige a geometria e a contagem esperadas para evitar aplicar a alteração em outro tile.

```powershell
& Tools/Navmesh/Connect-HospitalLegacyGroundFloor.ps1 `
  -InputYnv lumen-sante/obj/Navmesh/Hospital-Legacy/rebuild/full_floors_1_2.ynv `
  -OutputYnv lumen-sante/obj/Navmesh/Hospital-Legacy/preview/ground_floor_portals_probe.ynv

& Tools/Navmesh/Inspect-YnvConnectivity.ps1 `
  -YnvPath lumen-sante/obj/Navmesh/Hospital-Legacy/preview/ground_floor_portals_probe.ynv `
  -OriginalPolygonCount 3064 -FirstFloorPolygonCount 544 -SecondFloorPolygonCount 354
```

O YNV de teste reabriu com 3966 polígonos. As 16 ligações das quatro pontes são recíprocas. Uma busca de grafo a partir do polígono vanilla 2509 alcança 357 dos 544 polígonos do piso térreo, incluindo `recept1`, `cor2`, `cor3` e `corlifts`. A comparação antes/depois encontrou só oito bordas originais alteradas; nenhum vértice ou flag dos 3962 polígonos anteriores mudou. As contagens de portais (18), pontos (1086) e ligações externas (231) permaneceram iguais. As passagens foram inspecionadas pelo MCP no Blender junto à colisão; isso ainda não comprova a travessia por NPCs no GTA.

`Tools/Navmesh/Report-HospitalLegacyComponents.ps1` agrupa os polígonos por ligações, relaciona cada grupo às salas do YTYP e marca os alcançáveis desde a rua. `Tools/Navmesh/Find-HospitalLegacyGaps.ps1` lista bordas abertas próximas de dois componentes escolhidos. O relatório completo temporário está em `lumen-sante/obj/Navmesh/Hospital-Legacy/preview/components.json`.

## Estado e pendências

- A malha base cobre recepção, corredores e vários cômodos dos dois pisos, mas não está pronta para NPCs. Antes da ponte experimental, não havia ligação do exterior para o piso 1 nem do piso 1 para o piso 2. O piso 1 tinha 25 componentes de grafo separados; o piso 2, outros 25.
- As quatro pontes comprovam que é possível serializar um percurso da rua até as duas alas principais e o corredor dos elevadores. Restam 187 polígonos do piso térreo fora desse percurso, incluindo áreas como salas de cirurgia, necrotério, farmácia e banheiro. Ainda falta verificar as passagens no jogo, unir os cômodos relevantes e modelar escadas ou outra passagem válida até o piso 2.
- O YTYP chama a área `x=1143,86..1149,51; y=-1571,87..-1566,49` de `ladder`. A inspeção pelo MCP encontrou apenas seis faces planas em `z≈34,03` na colisão do primeiro shell. A colisão do segundo shell não tem faces caminháveis nessa caixa. As duas colisões `id1_33_0.ybn` e `hi@id1_33_0.ybn` também não têm faces intermediárias entre `z=34,1` e `z=38,45` ali. O usuário escolheu adicionar uma escada física ao mapa.
- O estacionamento e outras superfícies em alturas diferentes não foram cobertos pelas duas alturas usadas.
- A inspeção estrutural e no Blender não substitui um teste de caminhada e roteamento de NPCs no GTA V Legacy.

## Candidata de escada física

`hospital_legacy_stair_collision_candidate.blend` contém uma cópia da colisão do primeiro shell com 20 degraus e um patamar inseridos na área `ladder`: dois lances de 1,5 m de largura, espelho de aproximadamente 0,223 m, saída em `z=38,5`. A colisão original tinha 13.848 faces; a candidata tem 14.100. O Sollumz exportou `candidates/id1_h_shell_1fl_col_stairs.ybn` em formato nativo Gen8; o CodeWalker reabriu o arquivo como `BoundComposite`. Este YBN é um candidato de trabalho: ainda não substitui o recurso original no DLC.

O modelo visível foi exportado pelo Sollumz como `candidates/id1_h_stairs_visible.ydr` em Gen8, com UV e cor por vértice; o exportador concluiu sem avisos e o CodeWalker reabriu o `Drawable`. Ainda faltam YTYP/YMAP para colocá-lo no mundo e a inserção em uma cópia do DLC. Com `-Floor1CollisionOverride Navmesh/Hospital-Legacy/candidates/id1_h_shell_1fl_col_stairs.ybn`, `Build-HospitalLegacyFloors.ps1` regenerou uma célula temporária de 3.948 polígonos em `lumen-sante/obj/Navmesh/Hospital-Legacy/stair_rebuild/`. Ela preserva os 231 links externos, mas seus polígonos internos mudaram de índice; as quatro pontes antigas precisam ser reconstruídas nessa célula.

`Tools/Navmesh/Audit-HospitalLegacyYnv.ps1` compara propriedades estruturais do YNV. Para a célula com as quatro pontes, encontrou 231 ligações externas (mesma contagem vanilla), nenhum link local inválido, nenhum link novo sem volta e nenhum polígono novo de área degenerada. A malha continua com somente 361 polígonos adicionados alcançáveis da rua, contando as quatro pontes; os 354 polígonos do segundo piso continuam isolados.

Próximas etapas para concluir a parte 4: inserir a colisão candidata em uma cópia do DLC; gerar polígonos navegáveis nos degraus e ligações ao térreo e ao segundo piso; resolver os componentes restantes de cada piso pelas portas do MLO; reabrir e auditar a célula completa. Depois será possível testar a caminhada no GTA.

## OIV de teste antecipado

`Hospital-Legacy-Navmesh-Preview.oiv` instala somente o tile `navmesh[141][87].ynv` em `mods/x64f.rpf/levels/gta5/navmeshes2.rpf`. Ele contém a célula anterior à escada, com quatro pontes no térreo; serve para testar entrada → recepção → corredores com o DLC `hospital` já instalado. **Não testa a escada nem o segundo piso.** O script `Tools/Navmesh/Build-HospitalLegacyNavmeshPreviewOiv.ps1` verifica AreaID, contagem de polígonos, manifesto, entradas ZIP e SHA-256 do YNV incorporado. O hash do OIV gerado é `1AFE3562B58A3CAC4A57EB611F82738CA027689C706CB56EF0B2EE7462925608`.

`Hospital-Legacy-Navmesh-Test.oiv` é o instalador único de teste: contém o `dlc.rpf` original do Hospital-Legacy, registra `dlcpacks:/hospital/` em `dlclist.xml` se necessário e instala o mesmo tile YNV de prévia. O script `Tools/Navmesh/Build-HospitalLegacyTestOiv.ps1` verifica o hash do DLC contra `dlc.sha256`, reabre o YNV, valida o manifesto e compara os hashes dos dois recursos dentro do ZIP. SHA-256 do OIV: `EA05A71C3092538BA4D04D5041F30B2023EEAE56D3C429751BAD0A014C93157E`. É um pacote de mapa e navmesh, sem a DLL do plugin. O instalador ainda não foi executado no OpenIV ou no GTA; escolha `mods`, com o jogo fechado. O segundo piso e a escada continuam fora desta prévia.

## Crash no teste de aproximação

Em 05/12/2026, o usuário relatou que o interior aparece, mas o GTA fecha ao se aproximar. O `crashreport` registra `0xc0000005` dentro de `GTA5.exe`, sem identificar o recurso causador. A extração de `mods/x64f.rpf` confirmou que o tile instalado tem SHA-256 `85F7051B59BA86D3AA2242F9A3F31B8DED36090BBA66506260799DB0CD6F246D`, idêntico ao da prévia. O `mods/update/x64/dlcpacks/hospital/dlc.rpf` tem SHA-256 `2F44EAE6D5246FDC3BF910BEC8C32DF191AF5ACAD00CFB91D66C03AA71E9B611`, idêntico ao mapa original. O parser do `rage-cli` abre o tile instalado, mas isso não comprova que o GTA consegue utilizá-lo. **Não reutilizar o OIV de teste até isolar a falha.**

`Hospital-Legacy-Navmesh-Restore.oiv` recoloca apenas `navmesh[141][87].ynv` original em `mods/x64f.rpf/levels/gta5/navmeshes2.rpf`; preserva o DLC hospital. Foi gerado por `Tools/Navmesh/Build-HospitalLegacyNavmeshRestoreOiv.ps1` com verificação de SHA-256 da origem e do arquivo no ZIP. O hash do OIV é `7E7498B1554E4C4DC2B8C28352330EFEEDE55560EBA2BEA68A3E4D6DA144CBAD`. Instalar em `mods` com o GTA fechado e repetir a aproximação do hospital. Se o crash desaparecer, a navmesh experimental fica isolada como causa provável; caso contrário, investigar mapa e outros mods antes de gerar outra célula.

O usuário instalou a restauração e confirmou que o crash desapareceu e é possível caminhar. Isso isola o YNV experimental instalado como causa do crash. A célula gravada pelo CodeWalker tinha 195.897 bytes; `rage-cli navmesh rewrite` a regravou com 199.129 bytes. Duas regravações consecutivas geraram SHA-256 idêntico `C511B321F64972F8FFEC1BA1E207CB3840FAB1AEF9CDF2D5B793DC6D76B32B0F`. As contagens e auditorias de links permaneceram iguais. A diferença binária é um indício de problema de serialização, mas ainda não comprova a causa exata.

`Hospital-Legacy-Navmesh-Diagnostic-Rewrite.oiv` instala somente a célula regravada e requer que o DLC `hospital` permaneça instalado. SHA-256 do OIV: `4292B15BB3EB427599CBF51991FA3AA16460674FFD529D4987ED711C98D99AAB`. O OIV foi reaberto, o manifesto de diagnóstico conferido e o hash do YNV no ZIP validado. Este é o próximo teste no jogo, com `Restore.oiv` como retorno caso o crash se repita.

O usuário confirmou que a célula regravada com pontes também crasha. Antes de testar novos polígonos, `rage-cli navmesh rewrite` foi executado sobre o tile vanilla sem modificar a geometria: 168.072 bytes na origem e 164.704 bytes na regravação, SHA-256 `7626A7CF8470FFC42D65124A6C2EF28129073E1120C5B439F39A314AB8509649`. `Hospital-Legacy-Vanilla-Rewrite-Diagnostic.oiv` instala somente essa regravação para distinguir erro do serializador de erro na geometria adicionada. SHA-256 do OIV `0020829E5A3DB2E4B3FED3F5588E02268EEB10071326835DEE43111B5D0EC41E`. Se este teste crashar, restaurar com `Hospital-Legacy-Navmesh-Restore.oiv` e corrigir o serializador antes de gerar mais células. Se funcionar, testar a geração do primeiro piso sem as pontes.

O usuário confirmou que o tile vanilla regravado **não** crasha. O `rage-cli` é, portanto, capaz de gravar pelo menos a célula original de forma utilizável pelo jogo. Foram preparados dois testes isolados, sem pontes, para localizar a etapa que introduz o crash:

1. `Hospital-Legacy-Floor1-Diagnostic.oiv`: vanilla + 544 polígonos do primeiro piso (3608 no total), YNV SHA-256 `39F3F9DE864C32D52FE91D7A99E015146CB7A47043F5EEB0227E5C93F0DD710E`, OIV SHA-256 `2C763D3B28CE178F13AC11C283AE0D0F22CA71A23248FEB99D6D0FF921F8E7EE`.
2. `Hospital-Legacy-Floors12-Diagnostic.oiv`: acrescenta também 354 polígonos do segundo piso (3962 no total), YNV SHA-256 `BC8269B96A6778F685C41B90094F703F3B9BD9CEC8CD5A5AECB14D89D6D82074`, OIV SHA-256 `D1F988C7327C93E4B7E7196DAC18E2EB8361C7604269D59DF21F73CF6F11B694`.

Testar nessa ordem, instalando em `mods` com o GTA fechado e repetindo a mesma aproximação. Se o primeiro crashar, não testar o segundo; restaurar o tile original. Se o primeiro funcionar e o segundo crashar, a falha entra na geração do segundo piso. Se ambos funcionarem, investigar a inserção das pontes e a reserialização posterior.
