# Hospital-Now — implementação

Proposta: [Hospital Agora](hospital-agora.md). Base: `23adeb3` na `main`, sem alterações locais. Branch: `milestone/hospital-now`. Planejamento e implementação pelo agente desta sessão, sem troca de modelo; não houve execução com Terra/Luna.

## Objetivo e decisões

Adicionar a página Hospital Agora ao website nativo do Central, com resumo, equipe, turnos, tempo restante, situação, atividade, localização/destino, filtros, ordenação, rolagem e detalhes. Consulta somente de leitura, inclusive fora do plantão do jogador. Não ampliar acesso a pacientes/agenda nem adicionar comandos de trabalho.

A escala semanal e os perfis já existiam em `StaffRoster`; a presença e o ócio em `AmbientPatrol`; consultas em `HospitalShift.Workers`; escoltas em `PatientEscort`; exames e visitas em `ExamProcedure`. Não havia uma fotografia unificada. O roster pode antecipar a chegada em dez minutos e manter o antecessor até liberar a tarefa/saída. Sessão sem roster mostra só funcionários conhecidos, sem inventar horários. As duas recepcionistas fixas também aparecem quando presentes, com identidades de sessão, função Recepção e horário indisponível, pois não possuem escala cadastrada nem tarefas clínicas atribuíveis.

## Contrato e integrações

- Novo `HospitalNow` reúne dados imutáveis por captura, resolve ocorrência semanal pelo calendário do GTA, sem avançar a simulação nem alterar escalas/reservas. Deduplicar por identidade persistente; incluir escalados não materializados e funcionários vivos de turnos anterior/próximo. Ausência física não implica disponibilidade.
- Atividade do responsável pela tarefa prevalece sobre reserva genérica; cancelamento/liberação deixam de produzir observação. Leitores de Workers, exames, escoltas e visitas não fazem chamadas a Update/Assign/Release. Local de tarefa versus destino são distinguidos explicitamente.
- Página nativa `AGORA`, índice 10, endereço `WWW_LOSSANTOSMEDICALCENTER_COM_S_AGORA`; navegação existente mantém Início, Pacientes e Agenda. Dados de equipe não incluem doença, diagnóstico ou ações clínicas.
- Slot 89: marcador de contrato, sequência, quantidade e totais, disponibilidade da escala/data, horário da captura e geração do plantão. Slots 8000+ contêm as linhas de equipe com identidade e mesma sequência. Publicar resumo após todas as linhas. AS valida sequência e geração para não misturar capturas parciais, acompanha heartbeat com tempo real e sinaliza dados desatualizados.
- Filtros/ordenação e detalhes são locais ao website, por ID estável. Atualizações preservam seleção e rolagem e não registram flags de trabalho. Guardas de plantão de pacientes e agenda permanecem intactas.
- Sem alteração de formato persistente ou migração. Acrescentar arquivos C# explicitamente ao `.csproj`, ActionScript ao build GFx e pacote OIV.

## Ciclos

1. **Equipe e horários — implementado e validado automaticamente:** contrato puro, ocorrência atual/anterior/antecipada e testes de meia-noite/semana/ano, ausência de presença e roster. Retirantes não passam a representar uma chegada antecipada do próximo turno. Recepcionistas de sessão são exibidas sem escala inventada.
2. **Atividades — implementado; integração GTA pendente:** observadores de ócio, consultas, escoltas, exames e visita de enfermagem. Precedência: procedimento/visita, escolta e Worker; reserva genérica fica não informada. Tarefas liberadas/canceladas deixam de fornecer observação e a captura exige reserva ainda ativa para aceitar o responsável. Atualizações não executam tarefas, não consomem RNG e não alteram reservas.
3. **Website — implementado e validado automaticamente; aparência GTA pendente:** resumo, navegação, lista, detalhes, filtros, ordenação, rolagem e detecção de desatualização. Cabeçalho compartilhado ampliado para quatro entradas. GFx reconstruído, reexportado e conferido; OIV gerado com integridade verificada.
4. **Validação — checks automatizados aprovados; GTA pendente:** build Debug, testes do contrato e navegação e regressão de equipe/Workers/autoridade aprovados. Roteiro de GTA abaixo ainda não executado pelo agente.

## Aceitação, riscos e recuperação

Cobrir todos os campos e estados da proposta e testar fronteiras do calendário, tempo não negativo, transições de tarefa, identidade e totais coerentes. Uma reserva sem responsável identificado mostra atividade não informada. Ler e atualizar a página não deve alterar a agenda de tarefas ou consumir RNG.

Riscos: revelar falsa presença, rótulo antigo após liberação, aceitar dados parciais, slots conflitantes e perder filtros/seleção em atualização. Validação automatizada cobre lógica e AS; aparência, limite real de texto/Scaleform, streaming, animações e correspondência com NPCs dependem de GTA V Legacy. Não atestar testes de jogo sem execução.

Não há decisão de produto bloqueante. Em falha de captura, sinalizar indisponibilidade; não gerar informações substitutas. DLL e OIV precisam ser atualizados juntos. Não fazer merge, push, Release ou mover a milestone para achieved nesta etapa.

## Evidências

Executado em 03/12/2026 na branch `milestone/hospital-now`:

- `./Skills/lumen-sante-build/scripts/Build-Plugin.ps1`: Debug .NET Framework 4.8 aprovado, sem erros ou avisos. DLL: `lumen-sante/bin/Debug/lumen-sante.dll`; pasta de distribuição `lumen-sante/bin/Debug/LumenSante/Diseases`, dez JSONs.
- `powershell -NoProfile -ExecutionPolicy Bypass -File Skills/lumen-sante-gameplay/scripts/Validate-HospitalNow.ps1 -AssemblyPath lumen-sante/bin/Debug/lumen-sante.dll`: aprovado. Fronteiras de turnos, domingo/segunda, ano, antecipação, encerramento, retrocesso do relógio, ausência, deduplicação, precedência, liberação, reserva sem tarefa conhecida, recepção sem escala, fallback e captura sem mutação dos dados de entrada. Script em UTF-8 com BOM para comparações de texto no Windows PowerShell 5.1.
- Com o mesmo `-AssemblyPath` Debug, aprovados também `Validate-SingleHospital.ps1`, `Validate-StaffRoster.ps1`, `Validate-Workers.ps1`, `Validate-CareAuthority.ps1`, `Validate-DoctorProfiles.ps1` e `Validate-MedicalAgenda.ps1`.
- `node Tools/Eyefind/Validate-HospitalNow.js`: aprovado com as funções ActionScript de produção executadas numa simulação de componentes Scaleform. Verifica renderização lógica, leitura fora do plantão, captura completa por sequência/geração, filtros, ordem cronológica, detalhe por identidade, rolagem, expiração/recuperação do heartbeat, geração nova sem botões antigos e ausência de comandos/alterações no dataset pelos controles. Isso não substitui um teste de pixels ou renderização no GTA.
- `node Tools/Eyefind/Validate-PatientNavigation.js`: aprovado para navegação existente, exames, rolagem, agenda e identidade do Central.
- `./Tools/Eyefind/Build-NativeEyefind.ps1 -EyefindGfx lumen-sante/obj/Eyefind/update/x64/patch/data/cdimages/scaleform_web/www_eyefind_info.gfx -FfdecJar lumen-sante/obj/Eyefind/ffdec/ffdec-cli.jar`: aprovado. Reexportação confirma `lumenReadNow`, `lumenNowRows`, `lumenRenderNow` e página AGORA no GFx gerado. Ambos os GFx foram copiados para `Packages/Resources/content/website`.
- `./Build-ResourcesPackage.ps1`: aprovado; `Lumen Santé - Resources.oiv` gerado e hashes das entradas conferidos pelo script.
- `git diff --check`: aprovado. Fontes novas incluídas explicitamente no `.csproj`; sem alteração do contrato de persistência ou da autoridade clínica.

Contrato final: slot 89 tem 11 valores `[2603, sequência, linhas, presentes, ocupados, disponíveis, relógioVálido, rosterDisponível, horárioCaptura, geraçãoPlantão, capturaDisponível]`. Cada linha a partir de 8000 tem 20 valores: ID, nome, função, rótulo de função, início, término, restante, situação, atividade, local/destino, flag de destino, disponível, presente, ocupado, estado do turno, sequência, minutos restantes, código de situação, término em minutos desde a época (string para ordenação cronológica) e código de área (`clinic`, `ward`, `support` ou `unknown`). Só o resumo publicado por último confirma a captura. Nenhuma linha contém ações ou parâmetros clínicos do paciente.

A página exige heartbeat novo ao abrir e oculta os dados após cinco segundos reais sem captura completa. Preserva controles e detalhe durante indisponibilidade, mas remove a seleção se o funcionário não existir na captura completa seguinte. Filtrar não exclui um detalhe selecionado ainda conhecido. Nomes longos são abreviados na lista e mantidos completos no detalhe.

## Correção após teste do usuário

A página inicial mostrava "Plantão encerrado" com o plantão do jogador ativo. O slot 92 usava comparação entre `shiftPlayer` e uma nova leitura de `Game.LocalPlayer.Character`, enquanto o slot 97 usava apenas `shiftPlayer != null`. Ambos agora usam o mesmo estado do controlador de plantão (`shiftPlayer != null`), inclusive para a geração de sessão do site. Debug recompilado e `Validate-HospitalNow.ps1`, `Validate-HospitalNow.js` e `Validate-PatientNavigation.js` aprovados novamente. A confirmação da tela no GTA com plantão ativo e encerrado permanece pendente.

Captura do GTA fornecida pelo usuário em 03/12/2026 revelou o anúncio padrão do Eyefind visível atrás do Hospital Agora e a linha de atualização renderizada como quadrados após renovação. `NowSite.as` agora desenha um fundo opaco na largura total, desde o topo da área de conteúdo até o fim da rolagem, e reaplica o formato da linha após trocar seu texto. `Validate-HospitalNow.js` ganhou verificações para cobertura e formato; passou. GFx reconstruído e OIV regenerado com integridade validada. A aparência após a correção ainda precisa ser conferida no GTA.

Ampliação solicitada em seguida: a leitura passou a classificar locais conhecidos como **Clínica** (diagnósticos/exames), **Enfermaria / Quartos** (internação) e **Recepção / Apoio**, deixando os demais como área não informada. A classificação usa o local ou destino realmente fornecido pela simulação; a linha distingue destino de presença física. O website mostra cartões com presentes/em atividade por área, filtro por área e rótulo na linha e no detalhe. **Emergência** é exibida como planejada e sem setor ativo, até o jogo ter quartos e tarefas próprios; não recebe funcionários inventados. O slot de funcionário ganhou o campo 20 com código de área, validado na leitura ActionScript. Build Debug, validador C# de áreas e validador ActionScript aprovados; GFx e OIV reconstruídos. Teste de aparência e correspondência com NPCs no GTA ainda pendente.

## Roteiro pendente no GTA V Legacy

1. Instalar DLL Debug, doenças e OIV atualizados; abrir **Agora** pelo computador e celular, dentro e fora do plantão. Conferir quatro links no cabeçalho, legibilidade, cliques e rolagem com lista longa.
2. Comparar nomes, funções e horários com a equipe; conferir as recepcionistas sem escala, os escalados ainda sem entidade, a troca de turnos, a antecipação, a finalização e a saída física.
3. Acompanhar um Doctor indo ao computador, chamando/aguardando paciente, consultando e visitando um leito. Acompanhar enfermeiro buscando/escoltando, preparando/realizando exame e visitando tratamento.
4. Interromper tarefas pelos fluxos normais, remover/recriar um NPC e conferir que não há atividade ou identidade duplicada/antiga. A leitura da página não pode alterar quem recebe a próxima tarefa.
5. Manter filtro, ordenação, detalhe e rolagem durante atualização. Encerrar/iniciar plantão e conferir que os controles locais continuam funcionais e que pacientes/agenda mantêm as permissões existentes.
6. Conferir recuperação de dados indisponíveis, relógio alterado, carregamento distante e retorno ao hospital. Captura sem roster/horário deve continuar explícita e não inventar informações.

Todos os ciclos têm código implementado e as verificações automatizadas pertinentes passaram. Nenhum teste visual ou de integração com NPCs foi executado pelo agente no GTA V. A proposta permanece em `ideas`, sem merge, encerramento ou Release nesta etapa. Os ajustes de Hospital Agora estão na branch `milestone/hospital-now`; os experimentos de mapa e navmesh estão separados em `feature/hospital-legacy-map`.
