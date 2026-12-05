{{/* Chart name. */}}
{{- define "hacek.name" -}}
{{- default .Chart.Name .Values.nameOverride | trunc 63 | trimSuffix "-" }}
{{- end }}

{{/* Release-scoped base name; components append -api, -web, -redis, -postgres. */}}
{{- define "hacek.fullname" -}}
{{- if .Values.fullnameOverride }}
{{- .Values.fullnameOverride | trunc 50 | trimSuffix "-" }}
{{- else }}
{{- $name := default .Chart.Name .Values.nameOverride }}
{{- if contains $name .Release.Name }}
{{- .Release.Name | trunc 50 | trimSuffix "-" }}
{{- else }}
{{- printf "%s-%s" .Release.Name $name | trunc 50 | trimSuffix "-" }}
{{- end }}
{{- end }}
{{- end }}

{{- define "hacek.chart" -}}
{{- printf "%s-%s" .Chart.Name .Chart.Version | replace "+" "_" | trunc 63 | trimSuffix "-" }}
{{- end }}

{{/* Selector labels. Usage: include "hacek.selectorLabels" (dict "ctx" $ "component" "api") */}}
{{- define "hacek.selectorLabels" -}}
app.kubernetes.io/name: {{ include "hacek.name" .ctx }}
app.kubernetes.io/instance: {{ .ctx.Release.Name }}
app.kubernetes.io/component: {{ .component }}
{{- end }}

{{/* Common labels. Usage: include "hacek.labels" (dict "ctx" $ "component" "api") */}}
{{- define "hacek.labels" -}}
helm.sh/chart: {{ include "hacek.chart" .ctx }}
{{ include "hacek.selectorLabels" . }}
app.kubernetes.io/version: {{ .ctx.Chart.AppVersion | quote }}
app.kubernetes.io/managed-by: {{ .ctx.Release.Service }}
app.kubernetes.io/part-of: hacek
{{- end }}

{{/* Image reference. Usage: include "hacek.image" (dict "ctx" $ "image" .Values.api.image) */}}
{{- define "hacek.image" -}}
{{- $registry := .image.registry | default .ctx.Values.global.imageRegistry }}
{{- $tag := .image.tag | default .ctx.Chart.AppVersion | toString }}
{{- if $registry }}
{{- printf "%s/%s:%s" (trimSuffix "/" $registry) .image.repository $tag }}
{{- else }}
{{- printf "%s:%s" .image.repository $tag }}
{{- end }}
{{- end }}

{{- define "hacek.imagePullSecrets" -}}
{{- with .Values.global.imagePullSecrets -}}
imagePullSecrets:
{{- range . }}
  - name: {{ . }}
{{- end }}
{{- end }}
{{- end }}

{{/* Name of the Secret holding all credentials (chart-created or existing). */}}
{{- define "hacek.secretName" -}}
{{- .Values.secrets.existingSecret | default (printf "%s-secrets" (include "hacek.fullname" .)) }}
{{- end }}

{{/* Public origin of the site, e.g. https://hacek.example.org */}}
{{- define "hacek.publicOrigin" -}}
{{- printf "%s://%s" .Values.scheme .Values.host }}
{{- end }}

{{- define "hacek.apiServiceUrl" -}}
{{- printf "http://%s-api:%d" (include "hacek.fullname" .) (int .Values.api.port) }}
{{- end }}

{{- define "hacek.redisConnection" -}}
{{- if .Values.redis.enabled }}
{{- printf "%s-redis:6379" (include "hacek.fullname" .) }}
{{- else }}
{{- required "externalRedis.connection is required when redis.enabled=false" .Values.externalRedis.connection }}
{{- end }}
{{- end }}

{{/* preStop hook: give the ingress time to drop the pod before SIGTERM. */}}
{{- define "hacek.preStop" -}}
{{- if gt (int .) 0 -}}
lifecycle:
  preStop:
    exec:
      command: ["sleep", "{{ . }}"]
{{- end }}
{{- end }}
