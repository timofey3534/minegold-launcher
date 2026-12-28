FROM python:3.12-alpine

# crond из busybox уже есть в alpine
RUN apk add --no-cache dcron

WORKDIR /app
COPY mod-updater.py .

# Создаём папки для данных
RUN mkdir -p /data/vanilla/mods /data/vanilla/shaderpacks \
             /data/neoforge/mods /data/neoforge/shaderpacks /data/neoforge/configs \
             /data/modded/mods

# Записываем cron-задачу (будет переопределена через CRON_SCHEDULE если нужно)
RUN echo "0 3 * * * python3 /app/mod-updater.py >> /var/log/minegold-updater.log 2>&1" \
    | crontab -

CMD ["sh", "-c", "python3 /app/mod-updater.py && crond -f -l 8"]
