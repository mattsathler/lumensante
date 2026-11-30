# Multiple Hospital â€” plano de implementaÃ§Ã£o

Proposta: [Multiple Hospital](multiple-hospital.md). **Status: encerrada com escopo reduzido; expansão suspensa até navmesh.** Base: `8dff772ebc7947fec4d9659d9ffaf10d14305f03`, versÃ£o de arquivo `1.0.0.3`; branch `milestone/multiple-hospital`. Planejamento revisado com GPT-6.1 Terra, esforÃ§o high; implementaÃ§Ã£o com GPT-6 Luna, medium, e integraÃ§Ã£o de checkpoints com GPT-6 Luna, medium. NÃ£o houve commit, merge ou push.

## Fechamento com escopo reduzido — 30/11/2026

O usuário autorizou explicitamente fechar esta milestone e fazer merge na main após adiar Multiple Hospital. A aceitação deste fechamento abrange a consolidação do trabalho preservado e as correções no Central Los Santos; não abrange a aprovação dos critérios originais de múltiplas unidades simultâneas. A expansão fica para uma futura milestone após criação/validação de navmesh, substituição da navegação manual e testes no GTA.

Proposta e plano foram arquivados juntos em `Docs/milestones/achieved` como registro deste encerramento de escopo reduzido. Os relatos anteriores de standby/implementação são históricos. O commit de preservação é `231c927`; o fechamento e o merge são registrados no histórico Git. Nenhum dado de hospital foi apagado.

Validação de fechamento: build Release passou; validadores HospitalCatalog, HospitalCaseCheckpoint, HospitalCaseEvolution, StaffRoster, DoctorProfiles, MedicalAgenda, Workers e CareAuthority passaram contra `lumen-sante/bin/Release/lumen-sante.dll`. AutomaticPathing passou com os arquivos de produção. O teste de navegação do website já havia passado na versão de código preservada. A DLL Release e os 10 JSONs de `bin/Release/LumenSante/Diseases` são os artefatos de plugin; o OIV geral versionado contém os recursos do website/mapa. Não há afirmação de novos testes visuais ou de integração no GTA neste fechamento.

## Estado verificado (histórico da implementação)

### Decisão vigente — standby em 30/11/2026

O usuário suspendeu a evolução de Multiple Hospital até aprender a criar navmesh para os interiores, com objetivo de substituir os pathings manuais. Até a retomada, somente o Central Los Santos Medical Center deve executar no jogo. `PluginEntryPoint` aplica essa restrição na inicialização, mesmo que existam definições de outras unidades com `Enabled=true`. Não apaga nem altera definições, agendas, equipe ou checkpoints das unidades preservadas.

O código atual, os pathings, os anchors, os recursos do website, os instaladores e as ferramentas/validadores desenvolvidos ficam salvos na branch `milestone/multiple-hospital`. Os pathings continuam sustentando o funcionamento atual do Central. Esta decisão não encerra a milestone e não atesta a aceitação de duas unidades simultâneas. As seções seguintes registram a implementação e as decisões anteriores; o bloqueio de produto vigente é este standby.

Para retomar: definir e produzir a navmesh do interior; validar caminhada, curvas, escadas, portas e acesso a anchors no GTA; integrar a navegação nativa ao runtime preservando isolamento de casos/equipe/agenda; só então retirar a restrição de inicialização ao Central e repetir os testes de múltiplas unidades. Nenhuma migração ou exclusão de dados faz parte deste adiamento.

- `PluginEntryPoint.cs` cria uma Ãºnica recepÃ§Ã£o, `HospitalStaffRoutes`, populaÃ§Ã£o e `StaffRoster`, alÃ©m de prÃ©-carregar um interior com pontos fixos.
- `Gameplay/HospitalShift.cs` concentra ponto de plantÃ£o, consultÃ³rios e internaÃ§Ã£o em campos estÃ¡ticos; o coordenador mantÃ©m casos, trabalhadores, agendas e browser. Seus arquivos parciais tambÃ©m precisam de auditoria.
- `HospitalStaffRoutes`, `HospitalExamRoutes`, `HospitalUpperFloor` e `WaitingRoom` contÃªm coordenadas e/ou topologia especÃ­ficas do Central. NÃ£o basta substituir o ponto de plantÃ£o.
- `Gameplay/StaffRoster.cs` grava `LumenSante/staff.json`, incluindo equipe, escala e uniformes.
- `Gameplay/DoctorProfiles.cs` grava `doctors.json` e fornece `Agendas/<doctor-id>/agenda.json`. `MedicalAgenda` mantÃ©m consultas e prontuÃ¡rios; isso nÃ£o equivale a persistir todo paciente em leito ou procedimento ativo.
- `HospitalShift.LoadDoctorAgenda` usa cache por `Guid` do mÃ©dico. O website Ã© atualizado pelo coordenador com slots, seleÃ§Ã£o de paciente e geraÃ§Ãµes de aÃ§Ãµes. `Tools/Eyefind` contÃ©m marca/textos do hospital e dashboard compartilhado.
- Encerrar o plantÃ£o do jogador nÃ£o deve ser confundido com descarregar populaÃ§Ã£o e recursos da unidade. Auditar os fluxos de morte, reload, unload, saÃ­da e retorno antes de criar a troca.

## Arquitetura proposta

### Proteção de spawn contra cenário ausente e preservação do scroll

Identificada criação física incondicional de população durante a inicialização de runtimes simultâneos, apesar de IsHospitalAlreadyLoaded não confirmar colisão. CreateHospitalPopulation agora roda somente pelo callback com sceneReady; novos spawns/reposições da população também exigem sceneReady, e novas chegadas da espera deixam de usar backgroundSimulation como autorização de spawn. A inicialização de dados e os ticks clínicos permanecem independentes. Durante deslocamentos virtuais, NpcRoute congela a posição do ped e volta a liberá-la quando passa à caminhada física, evitando queda por gravidade em interiores distantes sem piso carregado. Os testes no GTA de spawn inicial, saída e retorno ainda são necessários.

Website: redimensionamento e registro de botões agora preservam CONTENT._y e desativam resetScroll durante atualização. O helper comum lumenResizePreservingScroll limita a posição ao novo fim quando o conteúdo diminui; a entrada real em outra página continua iniciando no topo. Pacientes, Agenda e Início usam o helper. Validate-PatientNavigation passou incluindo topo, meio, fundo exato, reset simulado do navegador, registro de botões e redução da altura. Recompilar GFX e OIV geral; correção de spawn também exige a DLL Debug.

### Exames solicitados visíveis no prontuário do website

A aba Exames filtrava exclusivamente status Completed (4), ocultando Pending (1), InProgress (2) e Processing (3), embora o backend já publicasse todos os estados nos slots 1000+. O filtro agora inclui os estados 1–4 e mostra rótulos distintos: Solicitado, Em realização, Em processamento e Realizado. Ver laudo permanece exclusivo de Completed. A aba Solicitar exames mantém o catálogo completo, e todas as linhas continuam condicionadas ao ID do paciente selecionado. O estado vazio informa ausência de exames solicitados ou realizados.

Validate-PatientNavigation.js passou com as funções de produção de visibilidade e status, cobrindo todos os estados, catálogo, dados ausentes e isolamento por paciente. A correção é de ActionScript/GFX; não muda a fila clínica ou a DLL. Recompilar e distribuir pelo OIV geral; apresentação no navegador GTA permanece pendente de validação visual.

### Disponibilidade da enfermagem para exames

O log instalado registrou conclusão de MRI no Central por Antonio Owens às 14:59:45 e novas requisições depois disso; portanto não comprovou ausência total de enfermeiros. Foram encontradas diversas tentativas de navegação ambiente sem chegada. `CanTakeExam` rejeitava enfermeiro caminhando, mesmo sem tarefa clínica. Agora uma tarefa clínica pode interromper circulação ambiente; `AssignToExam` libera o walker anterior e usa o waypoint mais próximo da posição real como origem. A primeira caminhada de exame/escolta inclui a aproximação a essa origem, preservando o contrato de acesso. Um profissional já atribuído, saindo ou aposentando continua inelegível. O spawn da escala prioriza enfermeiros antes de médicos quando as vagas estão disputadas e ignora cirurgiões desativados, sem alterar as escalas salvas.

Na inspeção desta sessão, a instalação continha somente o Central habilitado e o template St. Fiacre desabilitado; a definição `st-friacre.json` anteriormente calibrada não estava presente. Não foi recriada nem sobrescrita. Build Debug passou; validação em jogo da interrupção de circulação e início dos exames permanece necessária.

### Idles por uso e blips de calibração (implementados; teste GTA pendente)

Novo grupo `idle`, binding `idle`, e flags persistidas `AllowProfessionals`/`AllowGeneral`. O menu oferece checkboxes na criação e edição; criação abre o preview em pé para posicionamento. JSONs anteriores continuam válidos; as flags ausentes ficam falsas sem alterar os demais grupos. Layout separa os idles medidos por uso. StaffRoutes conecta cada idle ao waypoint gravado mais próximo e compartilha o mesmo ponto/reserva quando ambos os usos estão habilitados. A população configurável agora recebe roster e posições locais; Populate/Update deixam de ser bloqueados por tipo de layout. Sem destinos do tipo correspondente, novas chegadas ambientes não são criadas. Profissionais criados no idle iniciam ali, sem desvio pela recepção. A população inicial geral pula pontos ocupados; cirurgiões continuam desativados.

Captura de pathing mostra blips dos waypoints existentes (azul, deduplicados por chave) e dos capturados (amarelo). CancelRouteCapture centraliza a remoção em salvar, cancelar, fechamento do editor, falha de inicialização e perda do jogador. Dados de pathing não são regravados para exibir os blips.

Build Debug e validadores HospitalCatalog (incluindo as quatro combinações de flags de idle) e Workers passaram. Pendente GTA: checkboxes/preview, criação de profissionais pela escala, coexistência em ponto compartilhado, circulação nos idles locais e remoção de blips ao salvar/cancelar/morrer/recarregar.

### Auditoria de desvios fixos na navegação

O fluxo antigo de WaitingRoom forçava spawn -> porta -> idle -> vaga, mesmo quando o spawn já estava dentro do hospital. Foram removidas essas fases obrigatórias: chegada espontânea, retorno agendado, retorno de consulta e restauração da fila agora escolhem vaga livre e calculam a rota a partir da posição real do ped. `HospitalPath.FindRouteFromPosition` aproxima pela rede calibrada sem inserir nós temporários, sem teleporte para a origem declarada e sem impor porta/idle. `CanReceiveReturningPatient` exige vaga efetiva; o paciente só passa a pertencer à chegada após encontrar uma rota. Uma chegada por vez mantém a vaga de destino exclusiva até ocupação.

Também removida a passagem obrigatória do enfermeiro pela recepção antes da coleta do paciente na escolta. AmbientPatrol calcula entrada até a recepção e saída até o spawn externo pelo grafo, sem uma fase de parada na porta. Trechos da porta continuam usados quando pertencem ao percurso calculado. Revisados diagnóstico, transferências de leito, exames e alta: já usam FindRoute, mantendo apenas aproximações locais dos anchors e transições necessárias para animações. As coordenadas legadas do Central e seus trechos explicitamente cadastrados foram preservados.

Build Debug e validadores AutomaticPathing e HospitalCaseCheckpoint passaram; o teste do grafo cobre chegada de posição interna sem retornar à porta/spawn e destino já alcançado. Pendente GTA: spawn interno e externo, retorno de consulta, espera sentada/em pé, fila cheia, escolta, saída ambiente e posicionamento final nos anchors. A auditoria não afirma validação de caminhada/colisão no jogo.

### Correção de navegação do prontuário no website

Atualizações repetidas de POPULATE_TEXT na mesma página deixaram de reinicializar a tela de pacientes. O estado de navegação só é inicializado ao entrar na página. Contexto temporariamente ausente durante a transmissão de dados não apaga a identidade selecionada; uma mudança real de contexto continua limpando a seleção. Se o paciente selecionado não estiver presente no snapshot momentâneo, o site mantém sua identidade e mostra carregamento com botão de retorno, em vez de voltar silenciosamente à categoria Aguardando.

`node Tools/Eyefind/Validate-PatientNavigation.js` passou cobrindo atualizações repetidas, contexto parcial, contexto estável, mudança real de hospital e reentrada na página. GFX recompilados com Build-NativeEyefind e script exportado conferido; recursos copiados para Packages/Resources/content/website. `Build-ResourcesPackage.ps1` gerou e validou o OIV geral. Alteração em ActionScript, sem mudança de DLL nesta correção. Pendente: instalar o OIV atualizado e testar clique no prontuário, exames e retorno à lista no navegador do GTA.

### Contrato de waypoint acessível (substitui a validação de colisão; implementado)

O usuário confirmou que o waypoint cadastrado mais próximo é sempre acessível, e curvas/escadas possuem trechos guiados. `HospitalPath.Automatic` agora une componentes desconectados pelos pares mais próximos (distância 3D), preservando todas as arestas explícitas e sem adicionar atalhos dentro de um componente já conectado. A rede é montada ao carregar, por união de componentes/Boruvka, sem sondagens, espera de streaming ou limites arbitrários de distância/altura. JSONs não são modificados. A busca por waypoint em hospitais configurados considera exclusivamente os pontos presentes nos trechos gravados; aproximações e pontos clínicos sintéticos deixam de competir como waypoint. Removidos também os filtros de 25 m para vincular anchors/salas/leitos/laboratório ao waypoint mais próximo. Sem nenhum waypoint, o módulo continua sem acesso utilizável.

`Validate-AutomaticPathing.ps1` passou com os arquivos reais do grafo: ponte imediata pelo par mais próximo, bidirecionalidade, exclusão de acessos sintéticos, contrato sem limite arbitrário de distância/altura, preservação da sequência de curvas/escadas e layout vazio. Build Debug passou. A revisão anterior por cápsulas/piso abaixo é histórica e foi substituída por esta decisão. Pendente: chamada e caminhada de pacientes entre recepção e consultórios no GTA; a acessibilidade geométrica agora depende da calibração garantida pelo usuário.

### Ligação automática de trechos (implementada; colisão no GTA pendente)

`HospitalPath.Automatic.cs` prepara candidatas entre componentes de pathing explícito usando buckets espaciais de 6 m. As candidatas são ordenadas pela distância e só recebem arestas bidirecionais após dois testes de cápsula (corpo/cabeça) e sondagens de piso a cada 0,75 m. Limites: 6 m por ligação, 0,6 m de diferença entre waypoints, 0,35 m entre amostras de piso e normal de piso Z >= 0,7. Usam-se colisões de mundo/objetos/vidro, excluindo peds e veículos transitórios. Resultados pendentes, inválidos, sem piso ou bloqueados não aprovam a conexão. Processamento assíncrono, no máximo uma sondagem nova por frame e 32 candidatas descartadas por tick, apenas com cenário local pronto e endpoints a até 60 m do jogador. Candidatas recusadas voltam à fila após 10 segundos reais. Componentes são unidos somente após aprovação; trajetos explícitos e JSON são preservados. A mensagem da chamada agora distingue rede ainda sem conexão e orienta carregar o trecho ou adicionar pontos intermediários.

Build Debug passou. `Validate-AutomaticPathing.ps1` compila os dois arquivos de produção do grafo com respostas controladas das nativas e passou: conexão bidirecional, resultado pendente/inválido, parede, falta de piso, nova tentativa, andares sobrepostos e limite de distância. O harness valida a máquina de estados, não a geometria do jogo. Ainda exige GTA: validar a ligação entre `pathing-0001` e `pathing-0004` no St. Friacre; parede entre salas próximas; porta fechada/aberta; corredor sem piso; andares sobrepostos e escadas explícitas. As assinaturas e estados das sondagens foram conferidos na referência primária citizenfx/natives (StartShapeTestCapsule, StartShapeTestLosProbe e GetShapeTestResult).

### Execução simultânea implementada (30/11/2026; integração GTA pendente)

`PluginEntryPoint` inicializa uma tarefa de execução para cada definição habilitada e válida. `HospitalShift`, layouts de rotas, UpperFloor, ExamRoutes e WaitingRoom passam a manter configuração por instância. `HospitalPath.Routes` vincula escoltas e população às entradas e recepção da própria unidade; WorkerCoordinator recebe seu HospitalShift de origem. A navegação em segundo plano é decidida por percurso, pela distância da origem ao jogador, sem um sinal global que um hospital possa sobrescrever.

`HospitalDuty` registra as recepções e mantém somente o vínculo de plantão do jogador. Fora de plantão, apenas o contexto da recepção mais próxima processa interface, perfil e browser; durante o plantão, esse contexto permanece vinculado à unidade escolhida. Iniciar exige presença física na recepção, e a trava impede plantões simultâneos do jogador. Os comandos de console de troca de unidade e de início remoto foram retirados. Os loops clínicos das outras unidades continuam executando atualização de casos, agenda, workers, exames e checkpoint; encerrar o plantão não encerra o runtime. Relógio do plugin inicializado uma única vez. O carregamento não força streaming remoto sobre o cenário atual do jogador.

Build Debug e validadores HospitalCatalog, HospitalCaseCheckpoint, Workers e CareAuthority passaram. Artefato: `lumen-sante/bin/Debug/lumen-sante.dll`. Pendente no GTA: duas unidades habilitadas simultaneamente, blips e NPCs distintos, início/encerramento por recepção, atividade clínica enquanto o jogador está longe, streaming/colisão de MLO remoto, perfil global e browser após mudar o local do plantão. Não houve implantação automática da DLL, commit, merge ou push. As seções anteriores de troca por comando descrevem o comportamento substituído.

### Correção de arquitetura confirmada pelo usuário (30/11/2026)

O modelo anterior de alternar/descarregar o hospital ativo está rejeitado. Todas as unidades habilitadas devem inicializar seus próprios dados e continuar os seus sistemas mesmo quando o jogador estiver longe ou fora do plantão; não existe uma unidade global `activeHospital` que seja trocada por comando. A escolha é local e feita pelo jogador: ao chegar à recepção de uma unidade e iniciar o plantão, o contexto daquela unidade passa a ser o contexto interativo do jogador. Agenda, roster, casos, espera, workers e checkpoints continuam isolados por ID do hospital.

Implicação técnica: não iniciar vários `HospitalShift.Run` em paralelo com o estado atual. `HospitalShift.Configure`, `HospitalStaffRoutes.Configure`, `HospitalExamRoutes.Configure`, `HospitalUpperFloor.Configure` e `WaitingRoom.Configure` guardam layouts em campos estáticos, e o loop clínico inclui UI global, estado do jogador e natives. O próximo ciclo deve introduzir contextos de runtime por hospital e um coordenador único de frame/interação, separar ticks de simulação de interações que exigem o jogador, selecionar por proximidade da recepção e só então remover o comando `LumenSanteHospital`. Inicialização fora da área carregada pelo jogo deve manter a simulação clínica persistente/data-only; entidades e animações GTA são materializadas quando o mundo estiver carregado e próximas do jogador.

O comando `LumenSantePlantao` não pode iniciar plantão remoto: iniciar/encerrar deve passar pelo fluxo contextual na recepção. Comandos de depuração não devem escolher hospital nem colocar o médico em outro local. O comando pode ser removido quando o coordenador contextual substituir o fluxo atual.

Separar definiÃ§Ã£o imutÃ¡vel de hospital, contexto de execuÃ§Ã£o e dados persistidos. Um catÃ¡logo carrega/valida definiÃ§Ãµes; um controlador de plantÃ£o escolhe a unidade e controla transiÃ§Ãµes; o contexto contÃ©m rotas, populaÃ§Ã£o, equipe, agenda do mÃ©dico e casos. O coordenador clÃ­nico recebe esse contexto em vez de acessar coordenadas estÃ¡ticas.

Propor configuraÃ§Ãµes editÃ¡veis em `LumenSante/Hospitals/Definitions/<hospital-id>.json`, com cÃ³pias iniciais distribuÃ­das sem sobrescrever personalizaÃ§Ãµes. Definir esquema antes de codificar: versÃ£o, ID, nome, habilitaÃ§Ã£o, requisitos de interior, capacidades e referÃªncias entre pontos. Validar nÃºmeros finitos, limites, IDs Ãºnicos, acessos aos leitos/assentos, arestas e referÃªncias. IDs de hospital sÃ£o chaves seguras para caminho, nÃ£o nomes de exibiÃ§Ã£o. NÃ£o aceitar travessia de diretÃ³rio nem resoluÃ§Ã£o por proximidade para dados clÃ­nicos.

IDs iniciais propostos: `central-los-santos` e `st-fiacre`. Confirmar sua estabilidade no inÃ­cio da implementaÃ§Ã£o; nÃ£o derivar de nome de DLC mutÃ¡vel.

## PersistÃªncia e migraÃ§Ã£o

```text
LumenSante/
  doctors.json
  Hospitals/
    Definitions/<hospital-id>.json
    <hospital-id>/
      staff.json
      Agendas/<doctor-id>/agenda.json
      cases.json
```

Estrutura proposta, ainda sem contrato de serializaÃ§Ã£o implementado. Agenda continua pertencendo ao par `(hospitalId, doctorId)`; contexto, cache e permissÃµes usam essa chave. Casos tambÃ©m precisam de hospital, mÃ©dico responsÃ¡vel quando aplicÃ¡vel e IDs de prontuÃ¡rio/consulta. NÃ£o duplicar silenciosamente o mesmo caso entre agenda e snapshot: estabelecer uma fonte autoritativa e referÃªncias consistentes.

Migrar `staff.json` e agendas legadas exclusivamente ao Central. Copiar e validar antes de publicar, registrar conclusÃ£o e permitir repetiÃ§Ã£o idempotente. Preservar originais/backups, interromper em conflito de destino ou corrupÃ§Ã£o, nÃ£o criar cadastro vazio como recuperaÃ§Ã£o. A migraÃ§Ã£o nÃ£o atribui retrospectivamente um hospital diferente a autores antigos. `doctors.json`, doenÃ§as e os padrÃµes incorporados permanecem compartilhados.

Snapshot de casos deve versionar identidade/aparÃªncia, estado clÃ­nico efetivo e relÃ³gios, observaÃ§Ãµes e revisÃµes de autoria, medicamentos e aplicaÃ§Ãµes, solicitaÃ§Ãµes/resultados de exames, fila/consulta, internaÃ§Ã£o e ocupaÃ§Ã£o de leitos. NÃ£o serializar handles de entidades, callbacks, animaÃ§Ãµes, reservas fÃ­sicas ou cÃ¢meras. Reconstruir esses recursos de forma idempotente ao carregar.

NÃ£o prometer atomicidade de vÃ¡rios arquivos independentes: usar checkpoint com geraÃ§Ã£o/manifesto de commit ou outro protocolo validado para equipe/agenda/casos coerentes. Conservar a geraÃ§Ã£o anterior atÃ© validar a nova. Abertura e retomada falham com diagnÃ³stico se a configuraÃ§Ã£o mudou e invalidou um leito/rota; nunca deslocar paciente para coordenada arbitrÃ¡ria.

## Ciclos e critÃ©rios

### I â€” CatÃ¡logo e Central modular (implementado; gameplay no GTA pendente)

Extrair os pontos e capacidades usados por `PluginEntryPoint`, `HospitalShift` e parciais, `HospitalStaffRoutes`, `HospitalExamRoutes`, `HospitalUpperFloor`, `HospitalPath`, `WaitingRoom`, `HospitalReceptionist`, `HospitalComputer` e painÃ©is. Reutilizar regras clÃ­nicas e recursos comuns. Confirmar usos estÃ¡ticos adicionais com `rg` antes de editar.

AceitaÃ§Ã£o: Central apresenta paridade; configuraÃ§Ã£o incompleta Ã© rejeitada antes de spawn; duas definiÃ§Ãµes nÃ£o compartilham reservas estÃ¡ticas. Adicionar novos C# explicitamente ao `.csproj` e decidir distribuiÃ§Ã£o das definiÃ§Ãµes sem sobrescrever arquivos editados.

### II â€” Isolamento dos dados (implementado e validado por scripts)

Adaptar caminhos, roster, cache de agendas, consultas e autoria. Implementar migraÃ§Ã£o idempotente. Definir uniformes locais com padrÃµes globais de criaÃ§Ã£o. NÃ£o recriar identidades ao alternar.

AceitaÃ§Ã£o: mesmo mÃ©dico tem agendas independentes; equipe/escala/roupas de uma unidade nÃ£o alteram outra; leitura legada preserva IDs e registros; repetir migraÃ§Ã£o, destino existente e erro de escrita sÃ£o cobertos por testes.

### III â€” Checkpoint e retomada de casos (implementado; retomada no GTA pendente)

Requisito confirmado pelo usuÃ¡rio: salvar e retomar casos ao trocar. Levantar todos os estados de `HospitalShift`, Workers, `PatientClinicalState`, `ExamOrders`, exames, filas e internaÃ§Ã£o. Projetar e implementar snapshot antes da UI de troca. Guardar estado clÃ­nico e semÃ¢ntica de tempo sem repetir efeitos aplicados. Escolher pontos seguros para interromper procedimentos.

AceitaÃ§Ã£o: salvar/carregar cada estado suportado, tratar interrupÃ§Ã£o entre gravaÃ§Ãµes, preservar internaÃ§Ãµes e fila, restaurar autoria e nÃ£o duplicar dose/resultado. PolÃ­tica confirmada: continuar a evoluÃ§Ã£o clÃ­nica durante a ausÃªncia. Testar reconciliaÃ§Ã£o de tempo GTA e efeitos/expiraÃ§Ã£o dos tratamentos jÃ¡ aplicados, sem inventar doses ou aÃ§Ãµes clÃ­nicas.

### IV â€” SeleÃ§Ã£o e ciclo de vida (implementado; troca no GTA pendente)

Adicionar seleÃ§Ã£o de unidade ao fluxo de plantÃ£o. TransiÃ§Ã£o proposta: bloquear novas aÃ§Ãµes â†’ estabilizar tarefas â†’ salvar/validar checkpoint â†’ descarregar recursos da origem â†’ validar destino e carregar â†’ publicar novo contexto. Proteger operaÃ§Ãµes com ID/generation do contexto. Se o destino falhar apÃ³s descarregar, manter checkpoint recuperÃ¡vel e oferecer retorno seguro; nÃ£o alegar rollback de entidades jÃ¡ destruÃ­das.

AceitaÃ§Ã£o: ida/volta, reload e falhas nÃ£o perdem casos nem deixam atores, reservas, objetos, blips ou cÃ¢meras Ã³rfÃ£os. NÃ£o hÃ¡ teleporte implÃ­cito. Trocar mÃ©dico, morrer ou descarregar plugin usa o mesmo protocolo de seguranÃ§a onde aplicÃ¡vel.

### V â€” Website Ãºnico (implementado e empacotado; teste visual no GTA pendente)

Revisar `HospitalShift` (pÃ¡ginas, slots, proprietÃ¡rio e geraÃ§Ã£o das seleÃ§Ãµes), `HospitalComputer`, `BedManagementPanel` e `Tools/Eyefind/{HomeDashboard,HospitalSite,AgendaSite,PatientsSite,CommonHeader}.as`. Dados e aÃ§Ãµes carregam contexto de hospital e mÃ©dico; navegaÃ§Ã£o mostra nome da unidade. Invalidar aÃ§Ãµes antigas, inclusive clicks atrasados apÃ³s a troca. Sem plantÃ£o, renderizar indisponibilidade sem dados residuais. Atualizar GFX e OIV geral apenas se os filmes mudarem.

AceitaÃ§Ã£o: mesma URL/site atende ambas as unidades, sem vazamento de prontuÃ¡rios, agenda ou leitos; comando antigo de A nÃ£o altera B mesmo quando o Ã­ndice selecionado coincide.

### VI â€” St. Fiacre e regressÃ£o (bloqueado pela calibraÃ§Ã£o fÃ­sica no GTA)

Cadastrar MLO e levantar no GTA pontos reais, portas, recepÃ§Ã£o, assentos, consultÃ³rios, leitos, exames, acessos e grafo. Registrar dependÃªncias e calibraÃ§Ã£o reproduzÃ­vel. NÃ£o inventar coordenadas com base apenas no exterior ou em screenshot. Habilitar somente apÃ³s validaÃ§Ã£o completa das capacidades declaradas. Documentar cadastro de terceiro hospital.

AceitaÃ§Ã£o final: duas unidades jogÃ¡veis, ciclo completo de plantÃ£o e caso em cada uma, retorno a casos salvos, navegaÃ§Ã£o/colisÃ£o corretas e website contextualizado. Testar indisponibilidade do MLO sem crash.

## ValidaÃ§Ã£o e recuperaÃ§Ã£o

- Criar validadores para catÃ¡logo/grafo, caminhos/IDs, isolamento, migraÃ§Ã£o, checkpoints, prazos e falhas nas transiÃ§Ãµes, incluindo mensagens de website antigas.
- Executar `Validate-StaffRoster`, `Validate-DoctorProfiles`, `Validate-MedicalAgenda`, `Validate-Workers`, `Validate-CareAuthority` e os validadores clÃ­nicos afetados contra a DLL Debug gerada por `Skills/lumen-sante-build/scripts/Build-Plugin.ps1`.
- GTA: dois hospitais e o mesmo mÃ©dico; pacientes em espera, consulta, tratamento, exames e leito; troca/reload; falha de interior; portas/rotas/cleanup; site aberto durante transiÃ§Ã£o; uniformes e identidades apÃ³s reinÃ­cio.
- Preservar dados antes de qualquer migraÃ§Ã£o. Erro de dados nÃ£o autoriza descartÃ¡-los. Manter recuperaÃ§Ã£o por checkpoint anterior e registros claros da unidade afetada.

## Estado desta etapa

As decisÃµes de agenda por hospital, preservaÃ§Ã£o de casos e evoluÃ§Ã£o clÃ­nica contÃ­nua durante a ausÃªncia foram confirmadas pelo usuÃ¡rio. O estado acima registra o cÃ³digo implementado nesta branch; calibraÃ§Ã£o real de St. Fiacre e testes em jogo continuam necessÃ¡rios para a aceitaÃ§Ã£o final.

## ExecuÃ§Ã£o iniciada

ImplementaÃ§Ã£o: GPT-6 Luna, esforÃ§o medium; integraÃ§Ã£o de casos: GPT-6 Luna, esforÃ§o medium. RevisÃ£o de planejamento: GPT-6.1 Terra, high. O usuÃ¡rio confirmou evoluÃ§Ã£o clÃ­nica contÃ­nua nas unidades inativas. NÃ£o houve commit, merge ou push.

## EvidÃªncias intermediÃ¡rias da execuÃ§Ã£o

- CatÃ¡logo/configuraÃ§Ã£o: definiÃ§Ãµes incorporadas, preservaÃ§Ã£o de arquivos editÃ¡veis e esquema puro de pontos sem dependÃªncia de nativas. Central usa o layout legado; St. Fiacre continua desabilitado atÃ© calibraÃ§Ã£o real. NÃ£o confundir o registro de uma unidade com funcionamento no jogo.
- Parte fÃ­sica: resoluÃ§Ã£o dos pontos de StaffRoutes, UpperFloor, ExamRoutes e WaitingRoom por layout, grafo configurÃ¡vel e adaptadores de consultÃ³rios/leitos. Cache de arrays clÃ­nicos por contexto; configuraÃ§Ãµes de outra unidade nÃ£o usam coordenadas centrais como fallback. Build Debug passou nesta etapa; paridade visual e trajetos ainda nÃ£o testados no GTA.
- CalibraÃ§Ã£o: comandos para pontos, Ã¢ncoras, rotas, consultÃ³rios, leitos, validaÃ§Ã£o e habilitaÃ§Ã£o, com revisÃ£o fÃ­sica independente da versÃ£o do esquema. Guia em ../../install/hospitais.md. Os comandos ainda precisam de teste de uso no RAGE Plugin Hook.
- Website: novo slot92 contextual, cabeÃ§alho dinÃ¢mico, limpeza de seleÃ§Ãµes ao trocar e associaÃ§Ã£o de summary/agenda ao hospital+geraÃ§Ã£o para rejeitar payload antigo. AS recompilado com FFDec usando a cÃ³pia local do Eyefind; GFX incorporados ao OIV geral e hashes validados pelo gerador. Teste visual no jogo pendente.
- Validate-HospitalCatalog passou: defaults, preservaÃ§Ã£o, arquivo invÃ¡lido, terceiro ID completo, rotas com referÃªncias ausentes, grafo desconexo, unidade incompleta e IDs inseguros.
- Checkpoint por hospital salva casos ativos, leitos, filas, autoria, estado clÃ­nico, agenda vinculada, exames pendentes e aparÃªncia. HÃ¡ salvamento periÃ³dico de 60 segundos, ao encerrar o plantÃ£o e na saÃ­da do runtime. Troca exige salvar agenda e checkpoint; falha cancela a troca. RestauraÃ§Ã£o recalcula a evoluÃ§Ã£o clÃ­nica a partir do horÃ¡rio do jogo e grava o novo watermark antes de publicar os casos. Exames interrompidos retornam pendentes sem resultado fabricado; recursos fÃ­sicos sÃ£o recriados em locais lÃ³gicos seguros.
- HospitalCaseEvolution, HospitalCaseCheckpoint, DoctorProfiles e StaffRoster passaram apÃ³s o build final. O checkpoint valida ID do hospital e caminho correspondente, limites de dados, duplicatas e falhas de escrita; mantÃ©m o arquivo anterior quando uma gravaÃ§Ã£o falha.
- A seleÃ§Ã£o em runtime usa `LumenSanteHospital <hospital-id>`. IDs nÃ£o cadastrados, desabilitados ou invÃ¡lidos sÃ£o recusados antes de comeÃ§ar a transiÃ§Ã£o. A troca encerra recursos e reconstrÃ³i o runtime no destino, sem teleporte; o jogador inicia fora de plantÃ£o e precisa estar no ponto do plantÃ£o para iniciar.
- O GFX nativo do Eyefind foi recompilado e verificado pelo FFDec. O OIV geral foi reconstruÃ­do com `Build-ResourcesPackage.ps1`, que valida hashes das entradas.
- Build final: `Skills/lumen-sante-build/scripts/Build-Plugin.ps1 -Configuration Debug`, DLL em `lumen-sante/bin/Debug/lumen-sante.dll`.
- Validadores aprovados contra a DLL Debug: HospitalCatalog, HospitalCaseEvolution, HospitalCaseCheckpoint, DoctorProfiles, StaffRoster, MedicalAgenda, Workers, CareAuthority, MedicationCases, TemperatureCases, DiseaseCatalog e OutpatientEvolution.
- Persistem testes de GTA: troca ida/volta entre duas unidades calibradas, NPCs e leitos restaurados, exame interrompido, falha do interior, browser aberto durante troca, comando do console, animaÃ§Ãµes/rotas e aparÃªncia do site. St. Fiacre permanece desabilitado; seus pontos nÃ£o foram inventados nem medidos nesta sessÃ£o.

As verificaÃ§Ãµes locais nÃ£o substituem o teste final de ida/volta entre duas unidades calibradas. A milestone continua em ideas e nÃ£o foi encerrada; St. Fiacre precisa de calibraÃ§Ã£o fÃ­sica e teste no GTA antes de cumprir a aceitaÃ§Ã£o final.

## Ajuste de calibraÃ§Ã£o modular (em implementaÃ§Ã£o)

Nova decisÃ£o do usuÃ¡rio: a configuraÃ§Ã£o de anchors aceita listas dinÃ¢micas por ambiente, com rÃ³tulos em portuguÃªs e sem editar rotas/pathing pelo menu. Grupos: DiagnÃ³stico (computador mÃ©dico, cadeira de paciente e maca), MRI (maca e cadeira staff), Raio X (maca e cadeira staff), LaboratÃ³rio (mesa de anÃ¡lise), Enfermaria (camas) e Quartos (camas). NÃ£o oferecer mÃ¡quinas de soda ou outros anchors sem interaÃ§Ã£o.

O menu manterÃ¡ IDs/chaves apenas no JSON; a interface exibe nomes traduzidos e permite adicionar novos ambientes/leitos. Cada ambiente guarda bindings aos pontos medidos; o editor move e salva um ponto por vez. A ediÃ§Ã£o de rotas fica fora deste menu. Compatibilidade do JSON existente serÃ¡ preservada com lista vazia quando o campo estiver ausente; estruturas de gameplay atuais nÃ£o serÃ£o apagadas. Validar categorias, referÃªncias e limites no catÃ¡logo e documentar o fluxo.

### Resultado do ajuste de calibraÃ§Ã£o modular

- Implementado em `HospitalCatalog.AnchorGroups`: grupos dinÃ¢micos por tipo e bindings de funÃ§Ã£o para pontos, com IDs internos seguros e nomes localizados. JSONs antigos sem o campo continuam carregando como lista vazia.
- Implementado no RageNativeUI: seis categorias com submenus por ambiente/leito, botÃ£o `Adicionar novo`, rÃ³tulos de anchors em portuguÃªs e indicaÃ§Ã£o visual do que jÃ¡ foi medido. As chaves internas nÃ£o sÃ£o exibidas no fluxo normal do menu. A lista nÃ£o tem limite fixo por contagem; o arquivo continua sujeito ao limite geral de 1 MiB.
- O menu nÃ£o oferece pathing nem anchors de cenÃ¡rio sem interaÃ§Ã£o. Os comandos de rotas existentes permanecem separados. As coleÃ§Ãµes operacionais anteriores (`DiagnosticRooms`/`InpatientRooms`) foram preservadas para compatibilidade; este ajuste organiza e persiste grupos de calibraÃ§Ã£o sem trocar o modelo de navegaÃ§Ã£o do runtime.
- A validaÃ§Ã£o do catÃ¡logo rejeita tipos/papÃ©is desconhecidos, IDs duplicados, bindings repetidos e referÃªncias nÃ£o medidas quando a unidade estÃ¡ habilitada. NÃ£o permite substituir dados de paciente.
- ValidaÃ§Ã£o local: build Debug passou com `Skills/lumen-sante-build/scripts/Build-Plugin.ps1 -Configuration Debug`; `Validate-HospitalCatalog.ps1` passou cobrindo os seis tipos e rejeiÃ§Ã£o de papel invÃ¡lido; `Validate-HospitalCaseCheckpoint.ps1` passou apÃ³s remover o teto artificial de Ã­ndice 127.
- Pendente: conferir visualmente o menu e gravar anchors no GTA/RAGE Plugin Hook. NÃ£o houve implantaÃ§Ã£o desta DLL no diretÃ³rio do jogo.


### Correção de ativação incremental (implementada no catálogo; runtime modular pendente)

O usuário corrigiu o requisito: pontos de pathing/corridors não pertencem ao cadastro de anchors e um hospital não precisa da planta completa para ficar habilitado. Removi `HospitalLayoutSchema` e o recurso `HospitalRequiredPoints.json`, eliminei a exportação de template que preenchia pontos de navegação, e alterei a validação/seleção do catálogo para aceitar um `configured-v1` habilitado com pontos, grupos e rotas parciais ou vazios. `LumenHospitalPontos` agora lista somente anchors físicos registrados nos grupos; `LumenHospitalValidar` verifica estrutura sem exigir routes.

O comando de captura de pathing funciona fora do menu de anchors. `LumenHospitalPathing` escolhe o hospital cuja recepção/ponto de plantão está mais próximo do jogador, gera IDs técnicos automaticamente e registra waypoints em sequência; `LumenHospitalRota` permanece como alias. Trechos gravados se conectam ao repetir um nó já existente dentro de 0,75 m, e o runtime usa o grafo resultante para calcular percursos.

Para exames laboratoriais, o layout configurável expõe os anchors de mesa de análise. Se não houver laboratório ou se a mesa ainda não estiver ligada a um waypoint próximo, o exame usa coleta à beira do leito: o enfermeiro chega ao ponto de interação, executa uma animação breve de coleta e encerra ali. O pedido permanece em processamento até completar o prazo original do exame; a geração do resultado permanece no fluxo clínico existente.

O editor de hospitais também cadastra assentos individuais da espera da recepção. Eles usam as chaves `waiting.seat.N` já consumidas por `WaitingRoom`, mantendo a lista dinâmica e o preview sentado.
Se um hospital configurável ainda não tiver nenhum assento, a sala de espera permanece indisponível sem recorrer às coordenadas do Central; adicionar e medir assentos ativa a configuração no próximo carregamento.

Foi adicionada também a categoria dinâmica Recepção de Pé. Cada ponto usa uma animação idle em pé e passa a ser capacidade extra da fila quando os assentos estiverem ocupados. Os pacientes em pé continuam usando o fluxo normal de seleção e chamada.

A decisão de produto foi confirmada: módulos prontos devem iniciar e módulos incompletos devem ficar ocultos. A integração atual do gameplay ainda é monolítica e lê pontos fixos durante o início do plantão; a aceitação parcial pelo catálogo, sozinha, não torna segura a partida em um hospital vazio. O próximo ciclo técnico é derivar a disponibilidade por módulo dos grupos completos e proteger/ocultar cada fluxo do runtime antes de considerar esta mudança pronta para uso no GTA. Não implantar a DLL para testar seleção parcial até esse ciclo estar concluído.

Validação desta alteração: build Debug passou; `Validate-HospitalCatalog.ps1` passou cobrindo cadastro habilitado sem pontos/rotas/grupos, JSON parcial do St. Fiacre e grafo desconexo opcional; `Validate-HospitalCaseCheckpoint.ps1` passou.

### Calibração da entrada hospitalar e inicialização parcial (implementadas)

Adicionada ao editor a categoria única `Entrada do hospital`, com os anchors traduzidos Lado externo da porta e Lado interno da porta. Os bindings apontam para `staff.HospitalDoor` e `staff.HospitalDoorInside`, já consumidos pelas rotas de chegada; ao salvar, ambos são marcados como pontos de porta. A categoria não permite duplicação. JSONs existentes podem adicioná-la pelo menu e calibrar os dois lados sem perder os demais dados.

O construtor de rotas agora segue um fluxo separado para `configured-v1`: instala as arestas gravadas, conecta spawn/porta/recepção à rede próxima e não resolve o grafo fixo do Central. Se uma configuração antiga não tiver um dos anchors da entrada, ela usa outro ponto local da própria unidade como contingência; não usa coordenadas do Central. A população ambiente legada fica vazia nesse fluxo. `PluginEntryPoint` recusa a troca com mensagem clara se faltar `staff.Reception`, em vez de acessar uma chave inexistente.

Build Debug e `Validate-HospitalCatalog.ps1` passaram nesta atualização. Inspeção visual do menu, confirmação do aviso quando falta recepção e caminhada do paciente através da entrada ainda exigem execução no GTA V. Outros fluxos clínicos continuam dependendo dos `DiagnosticRooms`/`InpatientRooms` configurados e não foram validados por esta mudança.

### Ativação clínica a partir dos grupos configurados (implementada; teste GTA pendente)

O crash seguinte foi registrado no RAGE Plugin Hook às 00:18: `IndexOutOfRangeException` em `HospitalShift.Run`, na construção do menu do paciente. A definição tinha dois grupos `diagnostic` completos e próximos do pathing, mas as listas legadas `DiagnosticRooms`/`InpatientRooms` estavam vazias; o menu indexava a sala zero mesmo sem ela existir.

`HospitalLayout.From` agora materializa cada grupo `diagnostic` completo em uma sala operacional quando encontra waypoint próximo para a cadeira e a maca. O computador fornece a posição/heading do médico, a cadeira e a maca usam seus anchors, e o waypoint mais próximo da maca/cadeira conecta a sala à rede. Grupos `ward` e `room` completos também geram leitos operacionais quando há waypoint próximo. Registros explícitos nas listas legadas continuam tendo precedência. Sem salas válidas, chamada de pacientes e interação clínica são desativadas/guardadas, em vez de indexar arrays vazios. A configuração de leito configurável liga a aproximação à rede próxima, sem usar RecoveryCenter do Central.

Inspeção da definição `st-friacre.json`: os dois diagnósticos estão completos e seus anchors de cadeira/maca ficam a menos de 2,6 m do waypoint mais próximo; há também 6 leitos de enfermaria e 3 quartos calibrados. Build Debug passou com `Skills/lumen-sante-build/scripts/Build-Plugin.ps1 -Configuration Debug`; `Validate-HospitalCatalog.ps1` e `Validate-HospitalCaseCheckpoint.ps1` passaram. Teste real de consulta/internação e retomada de casos exige GTA V.

### Teste intensivo de chegada e simplificação dos comandos (implementados; teste GTA pendente)

Para facilitar a validação de pathing em hospitais `configured-v1`, a recepção inicia vazia e agenda chegadas em intervalos aleatórios de 1–2 minutos do jogo (aproximadamente 2–4 segundos reais). Cada paciente percorre a rota de spawn, porta, espera e vaga. A meta é limitada ao número de assentos e posições em pé cadastrados; ao liberar vagas, o agendamento continua até repor a capacidade. O comportamento de população do Central permanece igual. `WaitingRoom.Update` agora roda também nos hospitais configurados.

Removidas as exposições de console para cadastro/edição manual de anchors individuais e registros legados de consultórios/leitos. Permanecem criação do hospital com recepção, editor RageNativeUI, captura e composição de pathing, listagem/validação e habilitação/desabilitação. `LumenHospitalRotaPontos` permanece como ferramenta específica de pathing.

Pendente: instalar a DLL Debug manualmente e observar no GTA se vários pacientes percorrem corretamente a entrada e ocupam a fila de St. Fiacre; build e validadores locais são registrados após a execução desta alteração.
