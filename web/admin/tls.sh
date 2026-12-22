#!/bin/sh
set -eu
if [ ! -s /etc/nginx/local.key ]; then
 openssl req -x509 -newkey rsa:3072 -nodes -days 90 -subj /CN=localhost -addext subjectAltName=DNS:localhost -keyout /etc/nginx/local.key -out /etc/nginx/local.crt
fi
