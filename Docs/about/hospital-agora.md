# Hospital Agora

No website do Central Los Santos Medical Center, use **Agora** na navegação superior. A página acompanha a equipe NPC sem comandá-la e pode ser consultada fora do plantão do jogador, pelos caminhos existentes do computador e do celular.

O resumo mostra profissionais presentes, em atividade clínica identificada e disponíveis para tarefas. A lista reúne os funcionários escalados agora, mesmo que ainda não tenham sido materializados, e aqueles conhecidos pela simulação que estão chegando, finalizando ou saindo.

Os cartões de área distinguem **Clínica** de **Enfermaria / Quartos** e mostram quantos profissionais estão presentes e em atividade identificada em cada uma. **Emergência** está marcada como planejada: ainda não há setor operacional para atribuir à equipe. Recepção/Apoio e área não informada ficam fora dessas contagens. Quando a linha indica um destino, a área também se refere ao destino, sem afirmar que o funcionário já chegou lá.

Cada linha mostra nome, função, situação, início e fim do plantão, tempo restante, atividade e local ou destino. Uma chegada antecipada não conta como plantão iniciado. O fim do horário previsto mostra **Plantão encerrado**, sem forçar a saída de quem está trabalhando. Estar escalado não confirma presença; uma reserva sem tarefa identificada não revela um exame fictício.

Clique em **Área**, **Função** e **Situação** para alternar os filtros. **Área** inclui Clínica, Enfermaria/Quartos, Emergência e Apoio/sem área. **Ordenar** alterna nome e fim do plantão. Clique no nome para abrir ou fechar os detalhes, inclusive o nome completo quando abreviado na lista. Use a rolagem nativa para acompanhar a equipe. Filtros, ordenação, detalhe e posição de leitura são preservados nas atualizações; se um profissional sair da lista, seu detalhe é removido.

A captura é atualizada aproximadamente uma vez por segundo real e mostra o horário do jogo. A página exige uma captura nova após a abertura. Uma atualização parcial não substitui a última captura completa; se os dados deixarem de chegar por cinco segundos reais, a lista é ocultada e a indisponibilidade é sinalizada. Quando as atualizações retornam, a leitura se recupera automaticamente.

Sem escala ou relógio disponível, a página informa a limitação e não inventa horários. Funcionários de sessão e as duas recepcionistas fixas aparecem apenas quando conhecidos e vivos; as recepcionistas não têm escala cadastrada e não são consideradas disponíveis para tarefas clínicas.

Abrir a página, filtrar, ordenar e consultar detalhes só altera a apresentação. A equipe segue suas tarefas e os pacientes continuam sendo atendidos normalmente. As permissões de pacientes e agenda permanecem associadas ao plantão do jogador.

## Instalação e validação

Atualize a DLL e o `Lumen Santé - Resources.oiv` desta implementação juntos. O OIV contém o GFx com a nova página e navegação; a DLL envia os dados de equipe. A pasta `LumenSante/Diseases` continua sendo distribuída com a DLL. Não há migração de dados persistentes nesta milestone.

O contrato, o calendário e a navegação possuem testes automatizados. Aparência, interação nativa e correspondência das linhas com os NPCs ainda precisam de teste no GTA V Legacy, conforme o [plano Hospital-Now](../milestones/ideas/hospital-now-implementacao.md).
