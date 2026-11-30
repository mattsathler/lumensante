# Multiple Hospital

> **Standby por decisão do usuário em 30/11/2026.** O uso atual fica restrito ao Central Los Santos Medical Center. A implementação e as ferramentas de calibração permanecem preservadas nesta branch. A retomada depende de aprender/criar a navmesh dos hospitais para substituir os pathings manuais e validar a navegação no GTA. A milestone permanece em `ideas`, sem encerramento ou release de Multiple Hospital.

**Status:** standby até criação e validação de navmesh. Branch: `milestone/multiple-hospital`. [Plano técnico](multiple-hospital-implementacao.md).

## Objetivo

Manter todas as unidades hospitalares habilitadas inicializadas e funcionando independentemente da presença do jogador. O jogador escolhe onde trabalhar ao ir à recepção e iniciar o plantão naquele hospital. Cada unidade mantém equipe, agenda, casos e simulação clínica próprios; o website permanece compartilhado e mostra os dados do hospital do plantão atual. Adicionar outras unidades deve depender de configuração e calibração, sem copiar o coordenador clínico nem criar uma variante do website.

## Decisões confirmadas

- Cada hospital possui equipe persistente e escala próprias. Nenhum funcionário é compartilhado implicitamente entre unidades.
- A agenda é separada por hospital e por perfil médico. O mesmo médico pode ter agendas diferentes nas duas unidades.
- O website é único e usa o hospital do plantão ativo como contexto.
- Os casos evoluem e permanecem vinculados ao hospital de origem; o jogador pode encerrar um plantão e iniciar outro na recepção de outra unidade, sem descarregar nem trocar os runtimes hospitalares.
- Manter os perfis do jogador globais. A configuração do St. Fiacre ainda precisa ser levantada no jogo.

## Hospitais configuráveis

Cada unidade possui ID imutável, nome de exibição, versão da configuração, disponibilidade, interiores necessários, ponto de plantão, recepção, entradas, áreas de espera, consultórios, leitos, pontos de exames, grafo de navegação, portas e parâmetros de população. Capacidades opcionais devem ser explícitas; não usar coordenadas do Central como fallback para uma unidade incompleta.

Uma configuração inválida ou um interior indisponível deve produzir diagnóstico e impedir o início naquela unidade, mantendo o restante do plugin utilizável. O cadastro do St. Fiacre pode existir durante a preparação, mas sua ativação depende de calibração e teste real. Para concluir a milestone, as duas unidades precisam estar operacionais.

## Plantão local e continuidade

O plantão começa somente pela interação contextual na recepção da unidade onde o jogador está. Não há troca de hospital por comando nem seleção remota. A presença do jogador no ponto de plantão, um médico selecionado e o interior/colisão prontos são requisitos para iniciar; encerrar o plantão não descarrega o runtime nem interrompe a atividade da unidade.

Os casos e as tarefas continuam vinculados ao hospital de origem. A simulação clínica persiste mesmo quando o jogador está longe ou fora de plantão. Entidades, animações e tarefas físicas GTA são materializadas quando o interior está carregado; a ausência do jogador não deve congelar o estado clínico nem depender de NPCs dentro de um interior não carregado.

O retorno restaura identidade, aparência, prontuário, sinais e evolução clínica, tratamentos, exames, fila, leito e vínculo com a agenda. Reinício do plugin também deve preservar os casos salvos. Impedir duplicação de pacientes, medicações, resultados e ações dos trabalhadores.

**Política temporal confirmada pelo usuário:** os casos continuam evoluindo enquanto a unidade estiver inativa. Reconciliar o tempo do calendário GTA ao retornar, preservando efeitos e expiração dos medicamentos já aplicados e prazos de exames. Não gerar novas doses, atendimentos, resultados ou ações de trabalhadores que não tenham sido simulados. A passagem de tempo e suas consequências clínicas devem ser registradas sem duplicar efeitos. A agenda e a escala também seguem o calendário GTA, com tratamento explícito para datas inválidas ou relógio retrocedendo.

## Dados e website

Separar equipe, agenda e casos por ID de hospital. Migrar dados anteriores apenas para o Central, com backup e sem sobrescrever destinos existentes. Preservar IDs de funcionários, pacientes, consultas, registros e autoria clínica; nunca atribuir dados antigos ao St. Fiacre por proximidade do jogador.

Uniformes por função/sexo ficam, como proposta inicial, no cadastro de cada unidade, com os quatro padrões incorporados atuais como base. A personalização de uma unidade não deve alterar outra.

O website mostra claramente a unidade do plantão atual e só permite consultar ou alterar os pacientes, leitos, exames e agenda dessa unidade. Sem plantão ativo, mostrar estado indisponível; não expor dados de um contexto anterior.

## Entrega e aceitação

1. Central reproduz o comportamento atual a partir da configuração modular.
2. Central e St. Fiacre têm equipes, escalas, agendas e casos isolados, inclusive usando o mesmo perfil médico.
3. Todas as unidades habilitadas iniciam sem depender da presença do jogador e mantêm estados clínicos isolados; reinício preserva pacientes em espera, atendimento e internação sem duplicação ou perda de tratamentos.
4. Falha de configuração, interior, salvamento ou restauração não apaga dados nem deixa o contexto de uma unidade controlando a outra.
5. Um único site acompanha a unidade onde o jogador iniciou plantão e rejeita ações quando não há contexto interativo válido.
6. Configuração de uma terceira unidade é documentada e validada sem ramificações específicas no código clínico.

Não inclui transferência inter-hospitalar de pacientes, equipe circulando entre unidades, agenda global ou novo MLO. A simulação clínica de cada unidade ocorre em seu próprio contexto; peds e tarefas físicas são limitados pelo carregamento do mundo do GTA.
