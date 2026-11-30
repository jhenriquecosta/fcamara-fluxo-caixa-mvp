#!/usr/bin/env bash
# ── ULTRON PREVIEW · manifesto do projeto ──
# servicos: lancamentos-api(8080) consolidado-api(8081) postgres kafka
#           com --observability: elasticsearch(9200) kibana(5601) prometheus(9090) grafana(3000)
# compose: compose.yaml · solução: Cashflow.slnx
# ── descreve o que este script espera encontrar; mantenha-o verdadeiro ──
#
# ./start.sh                                → up (padrão): pré-requisitos, suíte, stack, saúde, painel
# ./start.sh up [--sem-testes] [--observability]
#                                           → sobe os 4 containers essenciais; --observability soma ELK e Prometheus/Grafana
# ./start.sh test                           → roda a suíte e mostra cada teste ao passar
# ./start.sh load                           → a prova de carga do RNF-2 (k6 no container; sobe a stack se preciso)
# ./start.sh demo                           → o roteiro narrado em curl: lançar → consolidado → estorno → idempotência
# ./start.sh status                         → o estado da stack e a saúde de cada serviço
# ./start.sh logs [serviço]                 → os logs do compose (segue)
# ./start.sh down [--volumes]               → derruba a stack; volumes só com a flag explícita
set -euo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")"

VERDE=$'\e[32m'; VERMELHO=$'\e[31m'; AMARELO=$'\e[33m'; NEGRITO=$'\e[1m'; ZERO=$'\e[0m'
ok()     { printf '%s✔%s %s\n' "$VERDE" "$ZERO" "$*"; }
falha()  { printf '%s✘%s %s\n' "$VERMELHO" "$ZERO" "$*"; }
aviso()  { printf '%s!%s %s\n' "$AMARELO" "$ZERO" "$*"; }
titulo() { printf '\n%s%s%s\n' "$NEGRITO" "$*" "$ZERO"; }

# As portas do host podem mudar quando 8080/8081 já estão em uso: LANCAMENTOS_PORT=18080 ./start.sh up
LANCAMENTOS_PORT="${LANCAMENTOS_PORT:-8080}"; CONSOLIDADO_PORT="${CONSOLIDADO_PORT:-8081}"
export LANCAMENTOS_PORT CONSOLIDADO_PORT
LANCAMENTOS_URL="http://localhost:$LANCAMENTOS_PORT"; CONSOLIDADO_URL="http://localhost:$CONSOLIDADO_PORT"

# nome do serviço → URL de saúde vista do host
URLS_ESSENCIAIS=(
  "lancamentos-api|$LANCAMENTOS_URL/health/ready"
  "consolidado-api|$CONSOLIDADO_URL/health/ready"
)
URLS_OBSERVABILIDADE=(
  "prometheus|http://localhost:9090/-/healthy"
  "elasticsearch|http://localhost:9200/_cluster/health"
  "kibana|http://localhost:5601/api/status"
  "grafana|http://localhost:3000/api/health"
)
PORTAS_ESSENCIAIS=("$LANCAMENTOS_PORT" "$CONSOLIDADO_PORT")
PORTAS_OBSERVABILIDADE=(3000 5601 9090 9200)

# O profile de observabilidade vale para tudo que o compose fizer nesta execução.
OBSERVABILIDADE=0
observabilidade_no_ar() {
  [[ -n "$(docker compose --profile observability ps --status running -q prometheus 2>/dev/null)" ]]
}
compose() {
  if ((OBSERVABILIDADE)); then
    CASHFLOW_ELASTICSEARCH_URL=http://elasticsearch:9200 docker compose --profile observability "$@"
  else
    docker compose "$@"
  fi
}
urls_saude() {
  printf '%s\n' "${URLS_ESSENCIAIS[@]}"
  ((OBSERVABILIDADE)) && printf '%s\n' "${URLS_OBSERVABILIDADE[@]}"
  return 0
}

# A versão do k6 fica fixa: a prova do RNF-2 precisa rodar igual na máquina de quem avalia.
K6_IMAGEM="grafana/k6:2.4.0"

stack_no_ar() {
  [[ -n "$(docker compose ps --status running -q 2>/dev/null | head -n1)" ]]
}

porta_ocupada() {
  (exec 3<>"/dev/tcp/127.0.0.1/$1") 2>/dev/null && exec 3>&- && return 0 || return 1
}

pre_requisitos() {
  titulo "Pré-requisitos"
  local faltou=0
  for comando in docker dotnet curl; do
    if command -v "$comando" >/dev/null 2>&1; then ok "$comando presente"; else falha "$comando não encontrado"; faltou=1; fi
  done
  if docker compose version >/dev/null 2>&1; then ok "docker compose presente"; else falha "plugin docker compose não encontrado"; faltou=1; fi
  if docker info >/dev/null 2>&1; then ok "daemon do Docker respondendo"; else falha "daemon do Docker parado"; faltou=1; fi
  if [[ "$faltou" == "1" ]]; then falha "instale o que falta e rode de novo"; exit 1; fi

  if stack_no_ar; then
    aviso "a stack já está no ar — o compose é idempotente, sigo para a atualização"
    return 0
  fi
  local ocupadas=()
  local portas=("${PORTAS_ESSENCIAIS[@]}")
  ((OBSERVABILIDADE)) && portas+=("${PORTAS_OBSERVABILIDADE[@]}")
  for porta in "${portas[@]}"; do porta_ocupada "$porta" && ocupadas+=("$porta"); done
  if ((${#ocupadas[@]})); then
    falha "porta(s) já em uso: ${ocupadas[*]} — libere-as ou rode ./start.sh down"
    exit 1
  fi
  ok "portas ${portas[*]} livres"
}

roda_suite() {
  titulo "Suíte"
  local saida
  if saida=$(dotnet test 2>&1); then
    printf '%s\n' "$saida" | tail -n 12
    ok "suíte verde"
  else
    printf '%s\n' "$saida" | tail -n 30
    falha "suíte vermelha — corrija antes de subir"
    exit 1
  fi
}

comando_test() {
  titulo "Build"
  if ! dotnet build Cashflow.slnx; then
    falha "build vermelho"
    exit 1
  fi
  ok "build verde"

  titulo "Testes — cada teste, na ordem em que passa"
  local projetos=0 falhas=0 projeto nome
  while IFS= read -r projeto; do
    projetos=$((projetos + 1))
    nome="$(basename "$(dirname "$projeto")")"
    printf '\n%s%s%s\n' "$NEGRITO" "$nome" "$ZERO"
    if dotnet run --project "$projeto" --no-build -- -reporter verbose; then
      ok "$nome"
    else
      falha "$nome"
      falhas=$((falhas + 1))
    fi
  done < <(listar_projetos_de_teste)

  if ((falhas)); then
    falha "$falhas projeto(s) com teste vermelho"
    exit 1
  fi
  ok "suíte verde em $projetos projeto(s)"
}

# Projetos de teste: os executáveis que referenciam xunit (Cashflow.Testing é biblioteca, não roda).
listar_projetos_de_teste() {
  local projeto
  for projeto in tests/*/*.csproj; do
    if grep -q 'xunit' "$projeto" 2>/dev/null && grep -q '<OutputType>Exe</OutputType>' "$projeto" 2>/dev/null; then
      printf '%s\n' "$projeto"
    fi
  done | sort
}

sobe_stack() {
  titulo "Stack"
  compose up -d --build
  if ((OBSERVABILIDADE)); then ok "containers criados (essenciais + observabilidade)"; else ok "containers criados (postgres, kafka, lancamentos-api, consolidado-api)"; fi
}

espera_saude() {
  titulo "Saúde"
  local prazo=240 inicio=$SECONDS
  local entrada
  while IFS= read -r entrada; do
    local nome="${entrada%%|*}" url="${entrada#*|}"
    local no_ar=0
    while ((SECONDS - inicio < prazo)); do
      if curl -fsS -o /dev/null --max-time 3 "$url" 2>/dev/null; then no_ar=1; break; fi
      sleep 2
    done
    if ((no_ar)); then ok "$nome  ($url)"; else falha "$nome não respondeu em ${prazo}s — veja ./start.sh logs $nome"; exit 1; fi
  done < <(urls_saude)
  ok "todos os serviços responderam"
}

aplica_elk() {
  titulo "ELK"
  bash observability/scripts/apply-elk.sh
  ok "política de ILM, template e data view aplicados"
}

painel() {
  titulo "No ar"
  printf '  Lançamentos API    %s   /scalar · /openapi/v1.json · /metrics · /health/ready\n' "$LANCAMENTOS_URL"
  printf '  Consolidado API    %s   /scalar · /openapi/v1.json · /metrics · /health/ready\n' "$CONSOLIDADO_URL"
  if ((OBSERVABILIDADE)); then
    cat <<'FIM'
  Kibana (logs)      http://localhost:5601
  Grafana (métricas) http://localhost:3000   (admin/admin)
  Prometheus         http://localhost:9090
  Elasticsearch      http://localhost:9200
FIM
  else
    printf '  Observabilidade    desligada — ./start.sh up --sem-testes --observability soma ELK e Prometheus/Grafana\n'
  fi
  cat <<'FIM'

  Próximos comandos:
    ./start.sh demo      o roteiro narrado (lançar → consolidado → estorno → idempotência)
    ./start.sh status    o estado e a saúde de cada serviço
    ./start.sh logs consolidado-api   os logs de um serviço (sem argumento: todos)
    ./start.sh down      derruba a stack (volumes só com --volumes)
FIM
}

comando_up() {
  local sem_testes=0
  for arg in "$@"; do
    case "$arg" in
      --sem-testes) sem_testes=1 ;;
      --observability) OBSERVABILIDADE=1 ;;
      *) falha "opção desconhecida para up: $arg"; exit 2 ;;
    esac
  done
  pre_requisitos
  ((sem_testes)) || roda_suite
  sobe_stack
  espera_saude
  ((OBSERVABILIDADE)) && aplica_elk
  painel
}

comando_status() {
  observabilidade_no_ar && OBSERVABILIDADE=1
  titulo "Containers"
  compose ps
  if ! stack_no_ar; then
    local respondendo=0
    for entrada in "${URLS_ESSENCIAIS[@]}"; do
      if curl -fsS -o /dev/null --max-time 2 "${entrada#*|}" 2>/dev/null; then respondendo=1; break; fi
    done
    if ((respondendo)); then
      aviso "nenhum container deste projeto compose (cashflow), mas há stack respondendo nas portas — de outro projeto? O ./start.sh up recusará enquanto elas estiverem ocupadas"
    fi
  fi
  titulo "Saúde"
  local fora=0 entrada
  while IFS= read -r entrada; do
    local nome="${entrada%%|*}" url="${entrada#*|}"
    if curl -fsS -o /dev/null --max-time 3 "$url" 2>/dev/null; then ok "$nome"; else falha "$nome  ($url)"; fora=1; fi
  done < <(urls_saude)
  ((fora)) && return 1 || return 0
}

# A stack é requisito da demo e da carga; quem quer ver o produto não deveria
# precisar lembrar do up. Sobe pelo mesmo caminho do up, sem a suíte.
garante_stack() {
  if stack_no_ar; then
    return 0
  fi
  aviso "a stack não está no ar — subindo (sem a suíte) antes de continuar"
  comando_up --sem-testes
}

# Um campo de um JSON plano, sem depender de jq.
campo() { sed -n "s/.*\"$1\":\"\{0,1\}\([^\",}]*\).*/\1/p" | head -n1; }

passo() { printf '\n%s▸ %s%s\n' "$NEGRITO" "$*" "$ZERO"; }

chamar() { # método url token [corpo] [idempotency-key] → imprime "status corpo"
  local metodo="$1" url="$2" token="$3" corpo="${4:-}" chave="${5:-}"
  local args=(-sS -X "$metodo" "$url" -H "Authorization: Bearer $token" -w '\n%{http_code}')
  [[ -n "$corpo" ]] && args+=(-H 'Content-Type: application/json' -d "$corpo")
  [[ -n "$chave" ]] && args+=(-H "Idempotency-Key: $chave")
  local saida; saida="$(curl "${args[@]}")"
  RESPOSTA="${saida%$'\n'*}"; STATUS="${saida##*$'\n'}"
  printf '  %s %s → %s\n  %s\n' "$metodo" "${url#http://localhost:*/}" "$STATUS" "$RESPOSTA"
}

esperar_consolidado() { # token dia saldoDiaEsperado
  local limite=$((SECONDS + 30)) saldo=""
  while ((SECONDS < limite)); do
    saldo="$(curl -sS "$CONSOLIDADO_URL/api/v1/consolidado/$2" -H "Authorization: Bearer $1" | campo saldoDia)"
    [[ "$saldo" == "$3" ]] && break
    sleep 1
  done
  chamar GET "$CONSOLIDADO_URL/api/v1/consolidado/$2" "$1"
  [[ "$saldo" == "$3" ]]
}

comando_demo() {
  garante_stack
  titulo "Demo — o caminho de um lançamento até o consolidado"
  local comerciante token dia chave id
  comerciante="$(cat /proc/sys/kernel/random/uuid 2>/dev/null || uuidgen)"
  token="$(curl -sS -X POST $LANCAMENTOS_URL/dev/token -H 'Content-Type: application/json' \
    -d "{\"comercianteId\":\"$comerciante\"}" | campo token)"
  [[ -n "$token" ]] || { falha "não obtive token em /dev/token (a stack está em Development?)"; exit 1; }
  ok "token de desenvolvimento para o comerciante $comerciante"

  passo "1. Crédito de 150,00 (Idempotency-Key nova) → 201"
  chave="$(cat /proc/sys/kernel/random/uuid 2>/dev/null || uuidgen)"
  chamar POST $LANCAMENTOS_URL/api/v1/lancamentos "$token" '{"valor":150.00,"tipo":"credito","descricao":"venda balcão"}' "$chave"
  id="$(printf '%s' "$RESPOSTA" | campo id)"; dia="$(printf '%s' "$RESPOSTA" | campo data)"

  passo "2. A mesma requisição de novo → a resposta original (201, mesmo id), sem gravar outro"
  chamar POST $LANCAMENTOS_URL/api/v1/lancamentos "$token" '{"valor":150.00,"tipo":"credito","descricao":"venda balcão"}' "$chave"

  passo "3. A mesma chave com outro corpo → 422"
  chamar POST $LANCAMENTOS_URL/api/v1/lancamentos "$token" '{"valor":999.00,"tipo":"credito"}' "$chave"

  passo "4. Débito de 40,00 → 201"
  chamar POST $LANCAMENTOS_URL/api/v1/lancamentos "$token" '{"valor":40.00,"tipo":"debito","descricao":"fornecedor"}' \
    "$(cat /proc/sys/kernel/random/uuid 2>/dev/null || uuidgen)"

  passo "5. Consolidado de $dia (outbox → Kafka → projeção): saldoDia 110"
  esperar_consolidado "$token" "$dia" "110.00" || aviso "a projeção ainda não chegou a 110 — veja ./start.sh logs consolidado-api"

  passo "6. Estorno do crédito: contra-lançamento imutável → 201"
  chamar POST "$LANCAMENTOS_URL/api/v1/lancamentos/$id/estornos" "$token" "" "$(cat /proc/sys/kernel/random/uuid 2>/dev/null || uuidgen)"

  passo "7. Segundo estorno do mesmo lançamento → 409"
  chamar POST "$LANCAMENTOS_URL/api/v1/lancamentos/$id/estornos" "$token" "" "$(cat /proc/sys/kernel/random/uuid 2>/dev/null || uuidgen)"

  passo "8. Consolidado após o estorno: saldoDia -40"
  esperar_consolidado "$token" "$dia" "-40.00" || aviso "a projeção ainda não chegou a -40 — veja ./start.sh logs consolidado-api"

  printf '\n'
  ok "demo concluída — derrube o consolidado (docker compose stop consolidado-api) e lance de novo: Lançamentos segue 201"
}

comando_load() {
  garante_stack
  titulo "Carga — RNF-2: 50 req/s no consolidado, no máximo 5% de falha"
  # Na rede do compose, e não em --network host: no Docker Desktop (macOS/Windows) o host
  # não compartilha o localhost com o container, e a carga falharia antes de começar.
  if docker run --rm --network cashflow_default \
       -e CONSOLIDADO_URL=http://consolidado-api:8080 \
       -v "$PWD/load:/scripts" "$K6_IMAGEM" run /scripts/k6-consolidado.js; then
    ok "carga concluída — o relatório acima é a evidência do RNF-2"
  else
    falha "a carga não passou dos limites do RNF-2"
    exit 1
  fi
}

comando_down() {
  local volumes=0
  for arg in "$@"; do
    case "$arg" in
      --volumes) volumes=1 ;;
      *) falha "opção desconhecida para down: $arg"; exit 2 ;;
    esac
  done
  titulo "Derrubando"
  if ((volumes)); then
    aviso "com --volumes os dados do PostgreSQL e do Kafka são apagados"
    docker compose --profile observability down --remove-orphans --volumes
  else
    docker compose --profile observability down --remove-orphans
  fi
  ok "stack derrubada"
}

case "${1:-up}" in
  up)       if (($#)); then shift; fi; comando_up "$@" ;;
  test)     comando_test ;;
  load)     comando_load ;;
  demo)     comando_demo ;;
  status)   comando_status ;;
  logs)     shift; docker compose --profile observability logs -f --tail=200 "$@" ;;
  down)     shift; comando_down "$@" ;;
  -h|--help|help)
    sed -n '2,16p' "$0" | sed 's/^# \{0,1\}//'
    ;;
  *)
    falha "comando desconhecido: $1"
    sed -n '2,16p' "$0" | sed 's/^# \{0,1\}//'
    exit 2
    ;;
esac
