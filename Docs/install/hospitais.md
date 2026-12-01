# Hospital Central Los Santos

O Lumen Santé opera exclusivamente no Central Los Santos Medical Center. A [Single Hospital](../milestones/achieved/single-hospital.md) remove o catálogo de unidades, os layouts configuráveis e os comandos `LumenHospital*`. As salas, leitos e rotas usam os pontos fixos do Central.

Inicie o plantão na recepção com um médico válido selecionado. O website continua sendo o site nativo do hospital, com pacientes, prontuários e agenda por médico. A calibração de assentos `LumenSanteAssento` permanece disponível.

## Dados e atualização

Os arquivos correntes ficam em `Plugins/LumenSante`:

- `doctors.json`: perfis e roupas dos médicos.
- `staff.json`: identidades, uniformes e escala da equipe.
- `Agendas/<doctorId>/agenda.json`: agenda, retornos e prontuários de cada médico.
- `cases.json`: checkpoint clínico do Central, versão 2.

Ao atualizar da Multiple Hospital, equipe, agendas e casos de `Hospitals/central-los-santos` são migrados individualmente. A fonte do Central é autoritativa na primeira migração, porque a raiz pode conter uma versão antiga. Um destino existente e diferente é preservado como `<arquivo>.pre-single-hospital.<id>.bak`. A fonte permanece intacta; `<arquivo>.single-hospital` registra a conclusão para impedir uma nova importação de dados antigos.

Se a fonte estiver inválida ou a publicação falhar, o componente afetado fica indisponível para gravação e registra o motivo no log. Corrija os arquivos a partir de cópias preservadas e recarregue o plugin. Os marcadores fazem parte do estado de migração: mantenha-os junto aos arquivos ao copiar uma instalação já migrada.

Dados e definições antigos de outras unidades permanecem fora do fluxo e não são importados nem apagados. Para voltar a uma versão antiga do plugin, use cópias compatíveis preservadas: o checkpoint v2 não é destinado à DLL anterior.

Atualize a DLL, a pasta de doenças e o [OIV de recursos](instalacao-recursos.md). A DLL e o website precisam usar o mesmo contrato de dados. A instalação, os NPCs e a retomada dos casos ainda exigem conferência no GTA V Legacy.
