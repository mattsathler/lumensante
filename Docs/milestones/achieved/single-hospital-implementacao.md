# Single Hospital — implementação

**Estado final:** encerrada em 30/11/2026 para o escopo entregue e aceito pelo usuário, após a correção da população. Release e nove validadores de gameplay aprovados, além da validação do website e do pacote. O registro de fechamento abaixo substitui as pendências de aceite das etapas de desenvolvimento, preservadas como histórico.

Proposta: [single-hospital.md](single-hospital.md). Base: `0699f73`, inicialmente em `experiment/central-navmesh`; branch de trabalho: `milestone/single-hospital`. Referência anterior à expansão: `8dff772`. Os dois documentos de ideias não rastreados foram preservados. Planejamento e implementação executados pelo agente desta sessão, sem troca de modelo; não houve execução com Terra/Luna.

## Escopo e inventário

O Central já era a única unidade ativada, mas `PluginEntryPoint` ainda carregava catálogo, resolvia layout e criava execução por unidade. `HospitalDuty` arbitrava o contexto global. Rotas, espera e salas tinham bindings configuráveis. Agendas, equipe e checkpoints usavam `Hospitals/<id>`. O website recebia identidade e geração de unidade no slot 92.

Remover catálogo, bindings e ferramentas exclusivas de expansão, fixar coordenadas do Central e inicializar uma única execução. Preservar checkpoints e evolução clínica do Central, permissões e autoria clínica, navegação corrigida, liberação da enfermagem, correções de população e navegação dos prontuários. Não restaurar indiscriminadamente os arquivos de `8dff772`.

## Dados e recuperação

Destino corrente: `LumenSante/staff.json`, `LumenSante/Agendas/<doctorId>/agenda.json`, `LumenSante/cases.json`. `doctors.json` não muda. Apenas a migração conhece a pasta antiga `Hospitals/central-los-santos`; dados de outras unidades nunca são carregados ou apagados.

Na primeira migração de cada arquivo, a cópia da pasta Central é a fonte autoritativa, pois a raiz pode conter uma versão anterior à expansão. Validar antes da publicação; se o destino existir e diferir, preservá-lo num backup com nome exclusivo e registrar a substituição. Manter a fonte intacta e registrar conclusão por arquivo para não reaplicar dados antigos nas próximas sessões. Falha não deve criar estado novo por cima de dados inválidos. Migração de checkpoint converte o contrato v1 por unidade para v2 do Central, mantendo IDs, exames, autoria e relógios. Sem fonte antiga, manter o destino atual.

## Ciclos e tarefas

1. **Inventário e plano — concluído.** Comparação com `8dff772`; identificadas correções independentes de entrada/saída sem pausa na porta, rota desde posição atual, população, migração de cirurgiões para médicos, snapshots clínicos e navegação do website.
2. **Execução única — implementado; GTA pendente.** Removidos catálogo, layout, arbítrio de unidades e calibração de novos hospitais. As rotas de equipe, exames e andar superior usam as definições fixas de `8dff772`. Preservadas as chegadas desde posição atual, entrada/saída sem pausa na porta, proteção contra sobreposição de população, prioridades de enfermagem e simulação distante.
3. **Dados e integrações — implementado e validado automaticamente; integração GTA pendente.** Migração validada e repetível; agenda por médico; checkpoint v2 único. Website com identidade fixa e invalidação por sessão de plantão. O slot 92 contém somente geração e estado do plantão; os slots 95 e 97 referenciam essa geração, sem ID de hospital. Corrigida a leitura da agenda para os oito campos do novo contrato.
4. **Limpeza — implementado e validado.** Removidos dados incorporados e validadores exclusivos da expansão; ajustados `.csproj`, documentação e pacote GFx/OIV. Os artefatos independentes do mapa alternativo NP Hospital foram preservados: não participam da inicialização do plugin e não habilitam outra unidade.
5. **Regressão — validação automatizada concluída; GTA pendente.** Build Debug sem erros ou avisos e nove validadores de gameplay aprovados, mais validação do website e integridade do pacote. Cenários físicos e visuais relacionados abaixo continuam pendentes.

## Riscos e validação

Principal risco: dados antigos na raiz e dados novos na pasta Central coexistirem. Backup e marcador por arquivo evitam perda e reaplicação. Outro risco é rotular como corrigido um comportamento físico não testado: rotas, colisão, cadeiras, população, passagem de escala, website e retomada no jogo exigem GTA V Legacy.

Não há decisão de produto bloqueante para os ciclos independentes. Preservar as regras clínicas existentes; alterações do contrato são restritas ao armazenamento e à remoção de unidade. Reversão manual usa os originais e backups preservados. Não fazer merge, push nem Release neste desenvolvimento.

## Evidências

Executado em 30/11/2026, na branch `milestone/single-hospital`:

- `./Skills/lumen-sante-build/scripts/Build-Plugin.ps1`: sucesso, Debug .NET Framework 4.8; artefato `lumen-sante/bin/Debug/lumen-sante.dll` e pasta `lumen-sante/bin/Debug/LumenSante/Diseases` com dez JSONs.
- Windows PowerShell 5.1, `powershell -NoProfile -ExecutionPolicy Bypass -File Skills/lumen-sante-gameplay/scripts/<script>.ps1 -AssemblyPath lumen-sante/bin/Debug/lumen-sante.dll`: aprovados `Validate-DoctorProfiles`, `Validate-MedicalAgenda`, `Validate-StaffRoster`, `Validate-Workers`, `Validate-CareAuthority`, `Validate-HospitalCaseEvolution`, `Validate-OutpatientEvolution`, `Validate-HospitalCaseCheckpoint` e `Validate-SingleHospital`.
- `Validate-SingleHospital`: ausência dos tipos/recursos da expansão; agendas por médico; fonte Central prevalece sobre raiz antiga com backup; repetição não reaplica fonte alterada; isolamento de arquivos de outras unidades; migração inválida bloqueia gravação; falha de publicação e nova tentativa; IDs da equipe preservados; checkpoint v1 convertido para v2 e rejeição de unidade incorreta.
- `Validate-HospitalCaseCheckpoint`: roundtrip v2 e migração v1 com um paciente, mantendo identidade e estado aleatório clínico; limites, duplicatas, preservação de arquivos inválidos e falha de gravação. A restauração no runtime bloqueia gravação automática até concluir, evitando substituir um checkpoint não restaurado ou cujo catálogo de doenças esteja indisponível.
- `node Tools/Eyefind/Validate-PatientNavigation.js`: aprovado para navegação, atualização parcial, troca real de sessão, exames, rolagem, agenda de oito campos e identidade fixa do Central.
- `./Tools/Eyefind/Build-NativeEyefind.ps1 -EyefindGfx lumen-sante/obj/Eyefind/update/x64/patch/data/cdimages/scaleform_web/www_eyefind_info.gfx -FfdecJar lumen-sante/obj/Eyefind/ffdec/ffdec-cli.jar`: sucesso; GFx gerados, reexportados para verificar incorporação e copiados para `Packages/Resources/content/website`.
- `./Build-ResourcesPackage.ps1`: sucesso; gerado `Lumen Santé - Resources.oiv`, com manifesto do Central e SHA-256 das entradas conferidos pelo script.
- `git diff --check`: sem problemas de whitespace.

Falhas intermediárias resolvidas: chamadas de instância a campos agora fixos; validadores antigos esperando dois argumentos de agenda; validação inicialmente executada sobre o Release antigo; conversão de argumentos PSObject na reflexão; indisponibilidade de execução de nativas do SDK fora do GTA (fixture de equipe passou a usar o contrato persistente, sem geração de aparência nativa). A execução final utiliza explicitamente a DLL Debug.

## Conferência pendente no GTA V Legacy

1. Instalar DLL Debug, doenças e OIV atualizado; carregar dentro e fora do hospital, conferindo que existe uma única equipe e um único plantão no Central.
2. Em cópia de uma instalação da Multiple Hospital, conferir equipe, agendas de dois médicos, retornos e pacientes ativos após migração e recarga, sem duplicatas; conferir logs e backups.
3. Iniciar e encerrar plantões, trocar de médico fora do turno, afastar-se e retornar ao Central e recarregar o plugin. Conferir continuidade, exames e expiração de medicações.
4. Exercitar consulta, escolta, internação em quarto e enfermaria, visita médica, visita de enfermagem, exames, alta, morte/interrupção e passagem de escala.
5. No website, conferir identidade fixa, lista e prontuário, agenda, seleção/rolagem e rejeição de ações antigas após encerrar/iniciar plantão. Conferir também abertura pelo celular e computador.

Não foram executados testes no GTA V nesta sessão. A implementação de todos os ciclos está entregue para esse teste; a milestone permanece em `ideas`, sem merge, push, encerramento ou build Release.

O parágrafo anterior registra a entrega Debug anterior ao aceite. Foi substituído pelo fechamento solicitado pelo usuário, documentado ao final.

## Correção após teste do usuário — população ausente

O usuário relatou que nenhum funcionário ou paciente aparecia no Central. A análise identificou um bloqueio comum em `PluginEntryPoint.IsHospitalSceneReady`: a criação de toda a população exigia um ID de interior não zero na recepção e igualdade com o ID do jogador. Mapas customizados podem não satisfazer essa identidade, impedindo que `CreateHospitalPopulation` seja chamado. Não foi disponibilizado log do jogo para confirmar os IDs efetivamente retornados na instalação do usuário.

Removida a dependência de identidade nativa do interior. `HospitalSceneReadiness` agora exige jogador vivo e válido a até 80 metros da recepção, colisão local carregada e estabilidade contínua de um segundo real. Perda de colisão, afastamento, troca/indisponibilidade do personagem e retrocesso do relógio reiniciam a espera. A população continua sendo criada uma única vez e o log explicita o novo requisito.

Build Debug recompilado com sucesso e sem avisos. `Validate-SingleHospital.ps1 -AssemblyPath lumen-sante/bin/Debug/lumen-sante.dll` aprovado, incluindo novos cenários de prontidão do cenário e os cenários anteriores de migração. `git diff --check` aprovado. O OIV não mudou nesta correção: basta substituir a DLL Debug e recarregar o plugin. O spawn físico de recepcionistas, equipe e pacientes ainda aguarda novo teste do usuário no GTA V Legacy.

## Fechamento Release — 30/11/2026

O usuário respondeu “Perfeito, vamos fechar essa milestone, mergear e fazer o push” após a correção da população. Registrado o aceite do escopo entregue e a autorização explícita de integração e envio. Isso não é evidência de testes individuais de todos os cenários do roteiro no GTA V; esses testes extensivos não foram executados pelo agente e permanecem como roteiro de regressão adicional.

Os cinco ciclos estão encerrados para o comportamento entregue e aceito. Proposta e plano movidos para `Docs/milestones/achieved`, com referências atualizadas. Hospital Agora permanece como proposta em `ideas`.

Validação de fechamento:

- `./Skills/lumen-sante-build/scripts/Build-Plugin.ps1 -Configuration Release`: aprovado, sem erros ou avisos; DLL em `lumen-sante/bin/Release/lumen-sante.dll`, acompanhada dos dez JSONs em `lumen-sante/bin/Release/LumenSante/Diseases`.
- Os nove scripts de gameplay listados nas evidências foram executados novamente em processos Windows PowerShell 5.1, todos com `-AssemblyPath lumen-sante/bin/Release/lumen-sante.dll`: aprovados, incluindo os cenários de prontidão do cenário adicionados após o problema de spawn.
- `node Tools/Eyefind/Validate-PatientNavigation.js`: aprovado novamente para navegação, exames, rolagem e contrato do Central.
- OIV conferido contra o manifesto e os dois GFx atuais; `git diff --check` e referências locais da documentação conferidos antes da integração.

A distribuição exige DLL Release, doenças e OIV compatíveis; os arquivos pessoais da instalação são migrados pelo plugin e não fazem parte do pacote. Não foi criada publicação de Release no GitHub.
