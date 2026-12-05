# Hospital Agora

**Estado:** implementação Hospital-Now na branch `milestone/hospital-now`; build e validações automatizadas registrados no [plano de implementação](hospital-now-implementacao.md). Aparência e integração com NPCs no GTA V pendentes. Consulte o [guia de uso](../../about/hospital-agora.md).

## Objetivo

Oferecer pelo próprio website do hospital uma visão do que está acontecendo naquele momento. O jogador acompanha os funcionários em plantão, o tempo restante de cada turno e a atividade atual de cada profissional. A página permite apenas observar e navegar pelas informações.

## Experiência no website

Adicionar uma entrada **Hospital Agora** à navegação existente, seguindo a identidade visual do site nativo do GTA V.

No topo, mostrar o hospital observado, o relógio do jogo e um resumo da equipe: profissionais presentes, em atividade e disponíveis. Os totais devem usar definições consistentes com as linhas da equipe; estar escalado não significa já estar presente ou disponível.

Separar visualmente **Clínica** (consultas, diagnósticos e exames) de **Enfermaria / Quartos** (internação e visitas). A **Emergência** aparece como área planejada, sem atribuição de profissionais até existir local e fluxo operacional próprios. Mostrar recepção/apoio e área não informada fora desses três setores. A área de uma tarefa em deslocamento é identificada como destino, não como localização física confirmada. Oferecer filtro por área junto aos filtros de função e situação.

A lista principal apresenta:

| Campo | Conteúdo |
|---|---|
| Funcionário | Nome persistente do profissional. |
| Função | Função efetiva no hospital, com rótulo em português. |
| Plantão | Horários de início e término da ocorrência atual do turno. |
| Tempo restante | Horas e minutos do jogo até o término previsto. |
| Situação | Em chegada, presente, finalizando atividade ou saindo, conforme o estado real. |
| Atividade atual | Descrição legível da tarefa que está sendo executada. |
| Local ou destino | Setor conhecido ou destino da tarefa, quando disponível. |
| Área | Clínica, Enfermaria/Quartos, Recepção/Apoio ou não informada, conforme local/tarefa conhecidos. |

Exemplo ilustrativo, sem representar funcionários ou horários reais:

> Ana Souza · Enfermagem · 08:00–16:00 · Restam 02h15
>
> Acompanhando paciente até Diagnóstico II.

Permitir filtros por função e situação, ordenação por nome ou término do plantão e rolagem. Abrir o detalhe de um funcionário apenas amplia a leitura de sua atividade, horário e local; não oferece comandos de trabalho.

## Atividades observáveis

Traduzir estados reais dos sistemas existentes em descrições como:

- Chegando ao hospital ou saindo do hospital.
- Disponível, circulando ou em uma interação ociosa identificável.
- Indo ao computador ou chamando paciente.
- Aguardando a chegada do paciente ou realizando consulta.
- Indo visitar um internado ou avaliando paciente no leito.
- Acompanhando paciente em deslocamento.
- Preparando ou realizando exame.
- Realizando visita de enfermagem.
- Finalizando uma atividade após o término previsto do plantão.

Esses rótulos são o escopo desejado, não uma afirmação de que todos os dados já estejam expostos. Cada descrição precisa ser sustentada pelo responsável pela tarefa. Uma reserva genérica não permite afirmar que o profissional está realizando um exame; um destino não deve ser mostrado como localização atual. Se a atividade não puder ser determinada, exibir **Atividade não informada**.

## Escala e presença

- Listar os profissionais do turno atual, incluindo escalados ainda em chegada, e os profissionais do turno anterior que continuam finalizando trabalho ou saindo. Identificar antecipações de chegada sem apresentá-las como turno já iniciado.
- Calcular os horários pelo relógio do GTA V e pela ocorrência da escala, incluindo viradas de dia e semana.
- Ao atingir o término previsto, mostrar **Plantão encerrado** e a situação efetiva, sem contagem negativa e sem forçar a saída do NPC.
- Distinguir funcionário escalado, presente e disponível. Ausência de entidade não prova disponibilidade.
- Se o roster persistente não estiver disponível, mostrar apenas dados conhecidos da equipe de sessão e sinalizar horários indisponíveis, sem inventar uma escala.
- O perfil do jogador não recebe escala ou tarefa automática inventada; esta primeira entrega acompanha a equipe NPC.

## Atualização e limites

Atualizar a página automaticamente enquanto estiver aberta, preservando filtros, seleção e rolagem. Mostrar a referência da última atualização e sinalizar indisponibilidade quando não houver dados atuais, sem apresentar dados antigos como atuais.

A leitura não deve reservar funcionários, alterar prioridades, iniciar tarefas ou interferir na simulação. Não incluir designação de pacientes, troca de função, mudança de escala, chamada de profissionais ou teletransporte.

O escopo é o Central Los Santos, acompanhando a direção [Single Hospital](../achieved/single-hospital.md). Consumir diretamente o estado do hospital único. A página pertence ao website nativo Scaleform/GFx, acessado pelos caminhos já existentes; não criar site HTML ou painel externo.

## Base verificada e integrações previstas

- `lumen-sante/Gameplay/StaffRoster.cs`: identidade, função e intervalos recorrentes da escala já existem. Será necessário expor a ocorrência atual do turno e seu tempo restante.
- `lumen-sante/Gameplay/AmbientPopulation.cs` e `AmbientPatrol.cs`: relacionam perfis a funcionários e distinguem presença, entrada e saída. Os estados ainda precisam ser reunidos em uma visão observável.
- `lumen-sante/Gameplay/HospitalShift.Workers.cs`: possui atribuições e etapas de trabalho dos Doctors. Expor descrições sem alterar as atribuições.
- Examinar os responsáveis por exames, escoltas e visitas de enfermagem para obter a atividade de cada profissional. Definir precedência para evitar rótulos contraditórios entre sistemas.
- `lumen-sante/Gameplay/HospitalShift.cs`: coordena o envio de dados ao website; integrar uma fotografia consistente do estado por atualização.
- `Tools/Eyefind`: contém o código ActionScript do website. A nova página exige integração com a navegação, geração de GFx e empacotamento dos recursos.

## Ciclos propostos

1. **Equipe e horários:** consolidar identidade, função, ocorrência da escala, presença e tempo restante numa leitura sem efeitos sobre o gameplay.
2. **Atividades:** expor tarefas de médicos e enfermagem, com local/destino e regras de precedência, inclusive cancelamento e liberação.
3. **Website:** implementar resumo, lista, detalhes, filtros e atualização automática; gerar e empacotar os recursos nativos.
4. **Validação:** conferir consistência entre a página e a simulação, transições de escala e comportamento visual no GTA V.

## Critérios de aceitação

- O jogador identifica quem está em plantão, o horário de término e o tempo restante de cada profissional pelo website.
- Consultas, visitas, escoltas e exames aparecem com descrições correspondentes à atividade efetiva; conclusão e cancelamento removem rótulos antigos.
- A chegada de substitutos e a saída de funcionários não duplicam pessoas nem confundem presença com disponibilidade.
- Viradas de dia e semana, término do turno durante tarefa e alterações do relógio não produzem horários incoerentes.
- A página atualiza sem recarregar continuamente a navegação, perder filtros ou reposicionar a lista.
- Abrir, filtrar ou fechar a página não altera reservas, escala, tarefas ou prioridades da equipe.
- Dados ausentes ou temporariamente indisponíveis são identificados explicitamente.
- Compilação e validações pertinentes passam; legibilidade, atualização e correspondência com NPCs são conferidas no GTA V Legacy.

## Expansões posteriores

Depois da equipe, considerar ocupação de leitos, filas de exames e um resumo de pacientes por setor na mesma área. Essas extensões não fazem parte da primeira entrega e não condicionam sua conclusão.
