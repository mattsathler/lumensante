# Configuração de hospitais

> **Milestone encerrada com escopo reduzido (30/11/2026).** Somente o Central Los Santos executa atualmente. A expansão fica adiada até a navmesh; cadastros e ferramentas são preservados. [Decisão e fechamento](../milestones/achieved/multiple-hospital.md).

As definições ficam em `Plugins/LumenSante/Hospitals/Definitions/<id>.json`. O ID identifica a unidade; `Name` é o nome mostrado. `Enabled` controla a disponibilidade para seleção e não exige que toda a planta esteja cadastrada.

## Calibração de anchors

No console do RAGE Plugin Hook:

- `LumenHospitalCriar "St. Fiacre"` cria e habilita o cadastro, grava os anchors mínimos da recepção/plantão na posição atual e abre o editor da recepção. O hospital novo não vira a unidade ativa automaticamente.
- Depois de salvar a recepção, recarregue o plugin para inicializar a unidade cadastrada. Todas as unidades habilitadas iniciam juntas, com seus próprios dados, NPCs, rotas e blips. Vá à recepção, pressione E e escolha Iniciar plantão. Encerre o plantão antes de assumir outra unidade; os demais hospitais continuam executando seus sistemas. Os comandos de seleção remota `LumenSanteHospital` e `LumenSantePlantao` foram retirados do console.
- `LumenHospitalEditar st-fiacre` abre as listas de Entrada do hospital, Espera da recepção, Recepção de Pé, Diagnóstico, MRI, Raio X, Laboratório, Enfermaria e Quartos. Em Entrada do hospital, adicione uma vez e calibre o lado externo e o lado interno da porta; os dois pontos alimentam a rota de chegada dos pacientes. Use `Adicionar novo` para cadastrar quantos assentos, pontos em pé, salas ou leitos forem necessários.
- Em Espera da recepção, cada item é um assento individual. O `NumPad 5` salva sua posição e o `NumPad 0` cancela; a sala de espera usa os assentos cadastrados no próximo carregamento do hospital.
- Em Recepção de Pé, cada item é uma posição de espera com animação idle. Os pacientes ocupam esses pontos quando todos os assentos estiverem ocupados; eles também entram na fila normal para serem chamados.
- Em hospitais configurados, os pacientes da espera chegam pela entrada e seguem o pathing até uma vaga. A recepção começa vazia para permitir observar o trajeto; depois, novas chegadas são tentadas a cada 1–2 minutos do jogo (aproximadamente 2–4 segundos reais), até ocupar todas as vagas calibradas. Quando uma vaga é liberada, o fluxo volta a preenchê-la. O Central mantém a população e o intervalo anteriores.
- Um hospital configurável sem assentos nem pontos em pé mantém a sala de espera indisponível, sem reutilizar as posições do Central; a configuração é ativada quando pelo menos um lugar de espera for medido.
- Cada sala apresenta somente os anchors físicos do tipo escolhido: Diagnóstico (computador médico, cadeira do paciente e maca); MRI e Raio X (maca e cadeira staff); Laboratório (mesa de análise); Enfermaria e Quartos (cama).
- Selecione um anchor para mover um NPC animado: NumPad 6/4 move X, 8/2 move Y, 9/3 move Z, 7/1 gira; Shift ajusta o passo; NumPad +/− alterna as poses sentadas e deitadas; NumPad 5 salva e NumPad 0 cancela. A pose inicial é escolhida pelo tipo do anchor (computador, cadeira, maca/leito ou mesa de análise).
- Os nomes mostrados são traduzidos. IDs e chaves técnicas ficam no JSON. O menu não cadastra corridors, rotas, pathing ou objetos sem interação, como máquinas de soda.
- Pathings são gravados separadamente do menu de anchors. `LumenHospitalPathing` inicia a captura no hospital mais próximo, calculado pela recepção (ou ponto do plantão, quando não houver recepção); `LumenHospitalRota` é um alias. Caminhe pelo trajeto e pressione NumPad 5 em cada waypoint, depois NumPad 0 para salvar; NumPad Decimal cancela. O ID do hospital e o identificador técnico do pathing são gerados automaticamente. Os waypoints consecutivos formam conexões bidirecionais; ao gravar um ramal, marque novamente um nó já existente (a até 0,75 m) para conectá-lo à rede. O plugin calcula os percursos pela rede após recarregar. Para montar uma rota usando chaves já cadastradas, use `LumenHospitalRotaPontos hospital nome ponto1,ponto2,ponto3`.
- `LumenHospitalPontos st-fiacre` lista apenas anchors físicos ainda pendentes. `LumenHospitalValidar st-fiacre` confere a estrutura atual sem exigir uma planta completa.
- `LumenHospitalHabilitar st-fiacre` habilita uma definição existente que esteja desabilitada. Os dados são gravados atomicamente e cópias `.bak` são preservadas.

Os anchors são salvos em `AnchorGroups`, cada item tem `Kind`, `Name` traduzido e referências aos pontos calibrados. JSONs antigos sem `AnchorGroups` continuam carregando como coleção vazia. A quantidade de itens não tem um teto fixo; o arquivo de definição continua limitado a 1 MiB.

## Estado de gameplay

### Pontos de idle e visualização dos waypoints

No editor `LumenHospitalEditar <id>`, abra **Pontos de idle → Criar ponto de idle**. Marque **Profissionais**, **Uso geral** ou ambos e selecione **Criar e configurar**. O preview usa animação em pé; NumPad 5 salva a posição e NumPad 0 cancela a medição. Os usos também podem ser alterados no submenu do ponto. Sem nenhuma opção marcada, o ponto permanece salvo, mas não é oferecido à população. Recarregue o plugin para aplicar posições/usos ao runtime.

Os idles de profissionais alimentam spawn e circulação da equipe local, usando `staff.json` e sua escala. Os idles gerais alimentam NPCs ambientes, separados dos pacientes da fila da recepção. Ambos se conectam ao waypoint gravado mais próximo; sem waypoints ou sem pontos profissionais medidos, não há posições válidas para spawn clínico. Um ponto compartilhado mantém reserva de ocupação. Cirurgiões continuam desativados. Os pontos de espera da recepção não são convertidos em idles de profissionais.

Ao executar `LumenHospitalPathing`, os waypoints existentes do hospital mais próximo aparecem no mapa em azul. Pontos capturados na sessão aparecem em amarelo. Pontos compartilhados entre trechos recebem um único blip. Os marcadores são temporários e removidos ao salvar, cancelar, fechar o editor ou perder o jogador durante a captura.

### Ligações automáticas de pathing

O cadastro garante que o waypoint mais próximo é acessível. Os anchors buscam exclusivamente os waypoints gravados, por distância 3D; aproximações e outros pontos criados pelo runtime não competem como waypoints. O plugin une componentes separados pelos pares mais próximos, nos dois sentidos, imediatamente ao carregar a definição. Não exige testes de colisão, proximidade do jogador, compartilhamento exato de um ponto ou limites arbitrários de distância e altura.

As sequências de curvas e escadas gravadas são preservadas. Só são adicionadas ligações entre componentes separados, sem criar atalhos dentro de um trajeto já conectado. Grave curvas e escadas como trajetos guiados e posicione os pontos conforme a garantia de acesso ao mais próximo. As conexões são registradas no log com o ID do hospital e não reescrevem o JSON. Recarregue o plugin após editar o cadastro.

Em hospitais configuráveis, grupos completos de Diagnóstico, Enfermaria e Quartos são ligados automaticamente ao runtime pelo waypoint gravado mais próximo. Grupos incompletos ou sem waypoints ficam indisponíveis. Sem salas de Diagnóstico utilizáveis, a chamada de pacientes permanece desativada. A equipe usa os idles profissionais locais; as coordenadas do Central não são usadas como fallback. MRI e Raio X seguem indisponíveis no runtime configurável.

Quando o módulo clínico de um hospital configurável estiver ativo, a coleta laboratorial usa o anchor de análise cadastrado, se houver waypoint de pathing próximo. Sem anchor de laboratório (ou sem acesso conectado à rede de pathing), o enfermeiro vai ao ponto de interação do leito, executa uma animação breve de coleta e encerra o atendimento ali. O exame continua em processamento até cumprir sua duração normal; então o resultado é liberado pelo fluxo clínico existente.
