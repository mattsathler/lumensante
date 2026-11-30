---
name: lumen-sante-dlc-maps
description: Audita mapas dlc.rpf do GTA V Legacy, corrige a ativação dos RPFs internos e gera instaladores OIV pelo OpenIV.
---

# Mapas DLC para GTA V Legacy

Use para preparar ou corrigir DLCs de mapa e empacotá-los como OIV. Trabalhe em uma cópia; não edite o jogo instalado como parte da geração do pacote.

## Referência confirmada no jogo

`Packages/Maps/Hospital-Legacy/dlc.rpf` preserva o mapa validado pelo usuário em 28/11/2026. O hash está em `Packages/Maps/Hospital-Legacy/dlc.sha256`. O instalador geral é `Lumen Santé - Resources.oiv`, gerado por `Build-ResourcesPackage.ps1`, que inclui também as fontes de `Packages/Resources`. A instalação usa `dlcpacks:/hospital/`. O NP Hospital fica em OIV opcional separado porque compartilha o prédio; não instrua instalar os dois mapas simultaneamente.

O DLC era encontrado pelo jogo, mas o log não mostrava a abertura dos arquivos internos. Após a limpeza das referências e dos áudios, o interior ainda não aparecia. A alteração final que funcionou foi configurar **os dois itens RPF_FILE do content.xml** com:

```xml
<overlay value="true" />
<disabled value="true" />
<persistent value="true" />
```

Preserve no RPF de metadados:

```xml
<contents>CONTENTS_DLC_MAP_DATA</contents>
```

Este resultado foi validado para esse mapa e essa estrutura de level pack. É uma referência para mapas semelhantes, não uma garantia universal. Não copie o nome `hospital` para outro DLC.

`Packages/Maps/NP-Hospital-Legacy/dlc.rpf` é a conversão estrutural do resource FiveM `np_4.0_hospital`. O pack usa o nome exclusivo `np_hospital` e tem um OIV independente, pois ocupa o mesmo prédio que o mapa do pacote geral. Instrua instalar apenas um desses dois mapas por vez; o instalador alternativo não desinstala o outro. Para recriá-lo, use `Build-NpHospitalDlc.ps1 -StreamDirectory <pasta-stream>` e depois `Build-NpHospitalPackage.ps1`. A conversão divide `.ydr`, `.ytd` e `.ybn` no RPF de modelos e `.ymap`, `.ytyp` e `_manifest.ymf` no RPF de metadata; não inclua o `fxmanifest.lua` no DLC Legacy. O script reabre os arquivos com CodeWalker e compara hashes descomprimidos dos recursos RSC7 e bytes do manifesto. A validação estrutural desse mapa não substitui o teste no GTA.

## Auditoria e correção

1. Leia `setup2.xml` e `content.xml` e inventarie os arquivos internos antes de editar. Confirme RPF7 e recursos Legacy. Prefira CodeWalker.Core para ler e escrever arquivos OPEN. Descubra uma biblioteca local disponível; a sessão de referência usou `CodeWalker.Core.dll` do DlcPackCreator v.1.1. Não baixe dependências sem necessidade.
2. Verifique `deviceName`, `nameHash`, caminhos físicos dos arquivos internos e referências de carregamento. Não deduza o nome de instalação apenas do nome externo `dlc.rpf`.
3. Para a estrutura semelhante à referência, aplique os três flags acima aos itens `RPF_FILE` dos arquivos de modelos e metadados. Mantenha os caminhos correspondentes em `filesToEnable`.
4. Remova de `setup2.xml` somente referências a changesets que não existem em `content.xml`. Remova grupos que ficarem vazios. No hospital, foram removidos `CCS_hospital_NG_INIT`, `CCS_hospital_NG_STREAMING` e `CCS_hospital_NG_TEXT`.
5. Preserve o changeset de mapa existente e seu grupo `GROUP_UPDATE_STREAMING`. A referência usa `EXTRACONTENT_LEVEL_PACK`, `isLevelPack=true`, ordem `2` e a condição literal `$level=MO_JIM_L11`. Não troque por `GROUP_STARTUP`, não remova essa condição e não altere a ordem por tentativa.
6. Preserve posições, rotações, modelos, colisões e o `_manifest.ymf` fornecido. Não regenere o manifesto binário com base apenas em nomes. Na estrutura validada, `.ymap`, `.ytyp` e `.ymf` estão no RPF de metadados; `.ydr`, `.ytd` e `.ybn` no RPF de modelos.
7. Exclua veículos, portas e áudios apenas quando solicitado. Identifique os arquivos e seus registros antes de removê-los; não exclua todo `.ymt` indiscriminadamente. No hospital foram removidos especificamente os arquivos de oclusão de áudio `2877344722.ymt` e `3719748670.ymt`. Não atribua o funcionamento exclusivamente à remoção deles.

## Gerar e verificar OIV

O OIV é um ZIP com `assembly.xml` na raiz e `content/dlc.rpf`. Use formato `package version="2.2"`, target `Five`, UUID próprio e metadados com `description footerLink="" footerLinkTitle=""`. Inclua `colors`, com `headerBackground useBlackTextColor="False"` e `iconBackground` (o OpenIV rejeitou pacotes sem esses campos).

O `content` do instalador deve:

- Adicionar `dlcpacks:/NOME/` em `update\update.rpf` → `common\data\dlclist.xml`, dentro de `/SMandatoryPacksData/Paths`, com condição XPath para evitar duplicar a entrada existente nas formas com barras normais ou invertidas.
- Copiar `source="dlc.rpf"` para `update\x64\dlcpacks\NOME\dlc.rpf`. O source resolve a partir de `content/` no ZIP.
- Para instalações aninhadas, usar o mesmo caminho relativo tanto no destino quanto no dlclist. Não remover outras instalações automaticamente.

Reabra o RPF gerado, confira XMLs, referências e caminhos e extraia todos os recursos. Compare hashes dos conteúdos descomprimidos dos arquivos preservados com a entrada original; a extração do CodeWalker e um arquivo RSC7 avulso podem ter representações comprimidas diferentes. Reabra o OIV e compare SHA-256 do RPF incorporado com o RPF gerado.

Informe quais arquivos foram alterados/removidos, destino e verificações realizadas. Oriente instalar na pasta **mods**, com o GTA fechado. Validação estrutural não substitui o teste no jogo. Quando houver falha, leia o log atualizado: distinguir abertura do DLC externo da abertura dos RPFs internos. Não diagnostique crash pela última linha do log nem declare que a porta é nativa apenas porque está bloqueada.
