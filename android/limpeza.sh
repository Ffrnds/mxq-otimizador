#!/sbin/busybox sh
# Vigia de memoria e armazenamento da MXQ.
# Fica dormindo; a cada INTERVALO segundos confere a caixa e so limpa se passar de um limite.
#
# Uso:
#   sh limpeza.sh           -> roda para sempre (e assim que o boot chama)
#   sh limpeza.sh agora     -> faz uma verificacao e sai (limpa se precisar)
#   sh limpeza.sh forcar    -> limpa tudo agora, mesmo sem atingir limite
#   sh limpeza.sh status    -> so mostra os numeros, nao mexe em nada
#
# Nunca apaga dados nem logins de apps: so cache e processos em segundo plano.

BB=/sbin/busybox
DIR=/data/local/limpeza
LOG=$DIR/limpeza.log
PIDFILE=$DIR/limpeza.pid

INTERVALO=300            # verifica a cada 5 minutos
DISCO_MIN_MB=600         # abaixo disso de espaco livre em /data: limpa caches
DISCO_ALVO_MB=1500       # ao limpar cache, tenta deixar ate isso livre
RAM_MIN_MB=120           # abaixo disso de RAM disponivel: fecha apps em segundo plano
TEMP_AVISO=85            # so registra no log (nao ha o que limpar contra calor)

PATH=/system/bin:/system/xbin:/sbin:$PATH

log() {
    echo "$($BB date '+%d/%m %H:%M:%S') $*" >> "$LOG"
    # mantem o log pequeno (ultimas 300 linhas)
    if [ "$($BB wc -l < "$LOG")" -gt 400 ]; then
        $BB tail -n 300 "$LOG" > "$LOG.tmp" && $BB mv "$LOG.tmp" "$LOG"
    fi
}

# A ultima linha do df termina sempre em "... Livre Uso% /data", mesmo quando o nome do disco quebra a linha.
disco_livre_mb() { $BB df /data | $BB awk 'END {print int($(NF-2)/1024)}'; }
ram_livre_mb()   { $BB awk '/^MemAvailable:/ {print int($2/1024)}' /proc/meminfo; }
temperatura()    { cat /sys/class/thermal/thermal_zone0/temp 2>/dev/null || echo 0; }

limpar_disco() {
    antes=$(disco_livre_mb)
    pm trim-caches ${DISCO_ALVO_MB}M >/dev/null 2>&1
    # registros de travamento antigos (o Android recria se precisar)
    $BB find /data/tombstones -type f -mtime +3 -exec rm -f {} \; 2>/dev/null
    $BB find /data/anr -type f -mtime +3 -exec rm -f {} \; 2>/dev/null
    $BB find /data/local/tmp -type f -mtime +1 -exec rm -f {} \; 2>/dev/null
    log "DISCO: ${antes}MB livres -> $(disco_livre_mb)MB apos limpar caches"
}

limpar_ram() {
    antes=$(ram_livre_mb)
    am kill-all >/dev/null 2>&1          # so processos em segundo plano; o app aberto continua
    sync
    echo 1 > /proc/sys/vm/drop_caches 2>/dev/null
    $BB sleep 3
    log "RAM: ${antes}MB disponiveis -> $(ram_livre_mb)MB apos fechar apps em segundo plano"
}

verificar() {
    d=$(disco_livre_mb); r=$(ram_livre_mb); t=$(temperatura)
    [ "$d" -lt "$DISCO_MIN_MB" ] && limpar_disco
    [ "$r" -lt "$RAM_MIN_MB" ] && limpar_ram
    [ "$t" -ge "$TEMP_AVISO" ] && log "CALOR: ${t}C - deixe a caixa em local ventilado"
}

$BB mkdir -p "$DIR"

case "$1" in
    status)
        echo "Disco livre: $(disco_livre_mb) MB (limpa abaixo de $DISCO_MIN_MB)"
        echo "RAM livre:   $(ram_livre_mb) MB (limpa abaixo de $RAM_MIN_MB)"
        echo "Temperatura: $(temperatura) C"
        if [ -f "$PIDFILE" ] && kill -0 "$(cat "$PIDFILE")" 2>/dev/null; then
            echo "Vigia: ATIVO (pid $(cat "$PIDFILE"))"
        else
            echo "Vigia: parado"
        fi
        echo "--- ultimas acoes ---"
        $BB tail -n 10 "$LOG" 2>/dev/null
        exit 0 ;;
    agora)
        verificar; exit 0 ;;
    forcar)
        limpar_disco; limpar_ram; exit 0 ;;
esac

# Modo continuo: evita rodar duas copias
if [ -f "$PIDFILE" ] && kill -0 "$(cat "$PIDFILE")" 2>/dev/null; then
    exit 0
fi
echo $$ > "$PIDFILE"
log "Vigia iniciado (a cada ${INTERVALO}s; disco<${DISCO_MIN_MB}MB, RAM<${RAM_MIN_MB}MB)"

# espera o sistema terminar de ligar
$BB sleep 120
while true; do
    verificar
    $BB sleep $INTERVALO
done
