# Single Hospital

**Estado:** encerrada em 30/11/2026 para o escopo entregue e aceito pelo usuário, após a correção do spawn. Release e validações automatizadas aprovados na branch `milestone/single-hospital`. Merge na `main` e push autorizados pelo usuário. Consulte o [plano e as evidências](single-hospital-implementacao.md).

## Fechamento

Entregue o funcionamento exclusivo no Central, com remoção da arquitetura de múltiplas unidades, migração validada dos dados do Central com backups, agenda por médico, checkpoint clínico único e website com identidade fixa. O spawn utiliza proximidade e colisão local estável, sem exigir identidade nativa de interior.

O usuário respondeu “Perfeito” à correção da população e solicitou o fechamento, merge e push. Esse aceite encerra o escopo entregue; não comprova execução individual de todos os cenários extensivos de migração, streaming, falhas, passagem de escala ou regressão no GTA V. O roteiro adicional permanece no plano, com essas limitações explícitas.

Distribuição: `lumen-sante/bin/Release/lumen-sante.dll`, os dez JSONs de `lumen-sante/bin/Release/LumenSante/Diseases` e `Lumen Santé - Resources.oiv`. Atualizar DLL e website juntos. Esta etapa não cria uma publicação de Release no GitHub.

As seções seguintes preservam o escopo e a estratégia usados no desenvolvimento.

## Objetivo

Reverter a expansão arquitetural introduzida por [Multiple Hospital](multiple-hospital.md) e concentrar o Lumen Santé exclusivamente no Central Los Santos Medical Center. Remover o suporte a múltiplas unidades, em vez de apenas manter as demais desativadas.

Esta decisão substitui, para o trabalho futuro, o adiamento da expansão até existir navmesh. O documento da milestone anterior permanece como registro histórico da entrega.

## Resultado esperado

- Uma única inicialização e um único hospital: o Central.
- Plantão, equipe, pacientes, leitos, exames e website vinculados diretamente ao Central, sem seleção, alternância ou isolamento entre hospitais.
- Agenda continua separada por médico, sem uma dimensão de hospital na operação corrente.
- Remoção de cadastro e ativação de outras unidades, configurações de expansão, comandos exclusivos de calibração de novos hospitais e caminhos de execução que só existem para múltiplas unidades.
- Website com identidade fixa do Central, preservando as regras de acesso ao atendimento e os fluxos atuais de pacientes e agenda.
- Documentação, validações, projeto e pacote de recursos coerentes com o modelo de hospital único.

## Estratégia de reversão

Antes de editar, identificar no histórico a base anterior à Multiple Hospital e revisar as diferenças até a versão atual. Classificar as alterações entre suporte a múltiplas unidades, adaptações exigidas por esse suporte e correções independentes.

A reversão deve retirar a arquitetura de expansão sem perder correções independentes de pacientes, equipe, exames, navegação e website que foram entregues no mesmo período. Usar a base histórica como referência de simplificação, conferindo o comportamento atual; não executar uma restauração indiscriminada de arquivos ou do repositório.

Os nomes dos componentes abaixo são pontos de investigação, não uma lista de arquivos a excluir integralmente. Quando um componente reunir expansão e comportamento útil do Central, remover a primeira responsabilidade e integrar a segunda no fluxo de hospital único.

## Áreas identificadas no código atual

- `lumen-sante/PluginEntryPoint.cs`: carregamento do catálogo e inicialização por definição de hospital.
- `lumen-sante/Gameplay/HospitalCatalog.cs`, `HospitalLayout.cs` e `HospitalDuty.cs`: cadastro, layout e contexto de funcionamento a revisar para simplificação.
- `lumen-sante/Gameplay/HospitalCalibration.cs`: ferramentas e comandos associados ao cadastro e à preparação de unidades; remover o escopo exclusivo da expansão. Ferramentas compartilhadas de posicionamento do Central precisam ser avaliadas separadamente.
- `lumen-sante/Gameplay/HospitalShift.cs` e integrações: identidade de unidade, caminhos de dados, coordenação e envio do contexto ao website.
- `lumen-sante/Gameplay/DoctorProfiles.cs`: a agenda atualmente recebe `hospitalId` e usa a pasta `Hospitals`; retornar ao vínculo operacional por médico.
- `HospitalCaseCheckpoint.cs` e `HospitalCaseEvolution.cs`: verificar o que foi introduzido para alternância de unidades e o que sustenta continuidade dos pacientes do Central. Não presumir que persistência e evolução clínica sejam inteiramente descartáveis.
- `Tools/Eyefind`, recursos incorporados, instaladores, scripts de validação e inclusões explícitas do `.csproj`: retirar dependências e referências ao modelo removido.

## Dados existentes

Definir durante o planejamento técnico o destino único de equipe, agenda e demais dados do Central. Levantar os formatos e caminhos reais antes de escolher a migração.

- Preservar perfis médicos, identidades da equipe, compromissos, retornos e prontuários existentes do Central.
- Fazer backup antes de migrar; não sobrescrever silenciosamente um destino já ocupado.
- A migração deve ser repetível sem duplicar registros e deve preservar os arquivos originais se houver falha ou conflito.
- Não importar dados de outras unidades para o Central nem excluir arquivos pessoais de instalações existentes. Dados antigos de expansão podem ficar arquivados e fora do fluxo.
- IDs de hospital podem ser lidos por uma camada de migração dos dados antigos; não manter por isso uma arquitetura de múltiplas unidades no funcionamento normal.

## Limites e comportamento preservado

O foco é a reversão do suporte a múltiplos hospitais. Não redesenhar doenças, tratamentos, medicações, agenda por médico, residência, aparência ou roupas.

Preservar a rotina do Central: recepção, consultas, internações, equipe autônoma, exames, altas e website. Preservar a continuidade clínica já entregue no Central, distinguindo essa responsabilidade dos mecanismos exclusivos de unidades inativas. Qualquer incompatibilidade concreta descoberta precisa ser registrada no plano antes de mudar a regra de produto.

## Ciclos propostos

1. **Inventário e base de comparação:** identificar os commits da expansão, os contratos atuais, as correções independentes e os dados que precisam de migração.
2. **Execução única:** simplificar inicialização, plantão, contexto, layout e coordenação para o Central; retirar o funcionamento de outras unidades.
3. **Dados e integrações:** eliminar a dimensão de hospital nos fluxos correntes, migrar dados do Central e adequar agenda, equipe, casos e website.
4. **Limpeza:** remover código, configurações, comandos, recursos e validações exclusivos da expansão; atualizar documentação e referências do projeto.
5. **Regressão:** compilar em Debug, executar os validadores pertinentes e conferir o atendimento completo no GTA V Legacy.

## Critérios de aceitação

- O plugin inicia e opera o Central sem depender de catálogo configurável ou identificação de outra unidade.
- Não há inicialização, seleção, troca ou simulação de hospitais adicionais.
- O website e o plantão funcionam diretamente para o Central, sem contexto residual de outra unidade.
- Dois médicos mantêm agendas independentes e recuperam os dados anteriores do Central após migração e recarga.
- Equipe, horários, pacientes, exames, medicações e autoria clínica não são duplicados nem perdidos na transição.
- Encerrar e reiniciar plantão, afastar-se do hospital e recarregar o plugin respeitam a continuidade prevista para o Central.
- As correções independentes identificadas no inventário continuam presentes e são cobertas pela regressão pertinente.
- Comandos e configurações exclusivos da expansão deixam de ser expostos; não restam inclusões quebradas no `.csproj` nem recursos obrigatórios de outras unidades.
- Build Debug e validadores pertinentes passam. Navegação, NPCs e website são conferidos no GTA V; verificações não executadas permanecem explicitamente pendentes.

## Relação com Hospital Agora

[Hospital Agora](../ideas/hospital-agora.md) passa a observar somente o Central. Sua implementação deve consumir o estado da equipe do hospital único, sem criar ou reintroduzir uma camada de múltiplos hospitais. A ordem recomendada é simplificar primeiro a base com Single Hospital e depois integrar a nova página.
