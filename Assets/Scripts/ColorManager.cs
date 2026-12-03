using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using Unity.Netcode;
using UnityEngine;

public enum TileColor
{
    RebeccaPurple, HotPink, NavajoWhite, Peru, Grey4
}

public class ColorManager : NetworkBehaviour
{
    //Variable sincronizada con el color seguro de cada ronda
    public NetworkVariable<TileColor> safeColor = new NetworkVariable<TileColor>();

    //Todos los tiles del escenario (guardados en TileGrid)
    [SerializeField] private List<ColorTile> tiles;

    //Materiales para los colores de los tiles
    [SerializeField] private Material[] colorMaterials;

    [SerializeField] private float roundDuration = 4;
    [SerializeField] private float timeBetweenRounds = 3;

    //Diccionario para guardar cuántos colores de cada tile quedan disponibles
    //Así nos aseguramos de que salga la misma cantidad de tiles de cada color
    private Dictionary<TileColor, int> availableColors = new();

    //El último color seguro que haya salido, para que nunca se repitan dos colores seguidos
    private TileColor lastSafeColor;

    private float roundTimer;

    [Header("UI")]
    [SerializeField] private TMP_Text safeColorTxt;
    [SerializeField] private TMP_Text roundTimeTxt;
    private void Start()
    {
        //Buscar el grid con todos los tiles y guardarlos
        TileGrid grid = FindFirstObjectByType<TileGrid>();
        //Guardar todos los tiles que tenga el grid
        tiles = new List<ColorTile>(grid.Tiles);

        //Añadir al diccionario todos los colores y la cantidad de tiles que habrá de cada color (7)
        for (int i = 0; i < 5; i++)
        {
            availableColors.Add((TileColor)i, 7);
        }
    }

    private void Update()
    {
        //Esto solo funcina si el jugador es el Host/Server
        if (IsServer == false) return;

        //Cuando se pulsa la F, comienza el juego 
        if (Input.GetKeyDown(KeyCode.F))
        {
            RandomizeColors();
            BeginRound();   
        }
    }

    void RandomizeColors()
    {
        //Crear un array con todos los colores aleatorios que se irán generando
        TileColor[] randomColors = new TileColor[tiles.Count];
        //Rellenar el array con colores aleatorios
        for (int i = 0; i < randomColors.Length; i++)
        {
            randomColors[i] = GetRandomColor();
        }
        //Sincronizar los colores con el resto de jugadores
        SyncColorsRpc(randomColors);
    }

    //Sincronizar los colores aleatorios para que todos los jugadores tengan los mismos
    //Los colores calculados se pasan como parámetro para que todos vean los mismos colores
    [Rpc(SendTo.Everyone)]
    void SyncColorsRpc(TileColor[] randomColors)
    {
        TileColor randomColor;
        int materialIndex = 0;

        //Asignar a cada tile su color correspondiente calculado por el server
        for (int i = 0; i < tiles.Count; i++)
        {
            randomColor = randomColors[i];
            //Calcular el índice del array de materiales para este color
            materialIndex = (int)randomColor;
            //Asignar el color y el material a cada tile
            tiles[i].SetupColor(randomColor, colorMaterials[materialIndex]);
        }

        //Actualizar el texto del color seguro cuando cambie su valor
        safeColor.OnValueChanged += UpdateSafeColor;
    }

    //Devuelve un color aleatorio de todos los posibles
    public TileColor RandomColor()
    {
        //Guardar el color actual como último color elegido
        lastSafeColor =  safeColor.Value;
        //Elegir un color aleatorio
        TileColor randomColor = (TileColor)Random.Range(0, 5);
        //Mientras elija el último color guardado, vuelve a calcular un color aleatorio
        while (randomColor == lastSafeColor)
        {
            randomColor = (TileColor)(Random.Range(0, 5));
        }
        return randomColor;
    }

    //Devuelve un color aleatorio para un ColorTile
    public TileColor GetRandomColor()
    {
        TileColor chosenColor = availableColors.ElementAt(Random.Range(0, availableColors.Count)).Key;
        availableColors[chosenColor] -= 1;
        if (availableColors[chosenColor] <= 0)
        {
            availableColors.Remove(chosenColor);
        }
        return chosenColor;
    }

    //Se añade al callback OnValueChanged de la variable color seguro
    void UpdateSafeColor(TileColor oldColor, TileColor newColor)
    {
        //Actualizar el nombre y el color del texto
        safeColorTxt.text = newColor.ToString();
        safeColorTxt.color = colorMaterials[(int)newColor].color;
    }

    [Rpc(SendTo.Everyone)]
    void FallTilesRpc()
    {
        //Mirar todas las tiles y tirar la que sean de un color NO seguro
        foreach (ColorTile tile in tiles)
        {
            //Cada tile que tenga un color no seguro se cae
            if(tile.assignedColor != safeColor.Value)
            {
                tile.Fall();
            }
        }
    }

    void BeginRound()
    {
        safeColor.Value = RandomColor();
        BeginRoundRpc(roundDuration);
    }

    [Rpc(SendTo.Everyone)]
    void BeginRoundRpc(float duration)
    {
        StartCoroutine(RoundTimerCrt(duration));
    }

    IEnumerator RoundTimerCrt(float duration)
    {
        //Cuenta atrás con el tiempo includido
        while (duration > 0)
        {
            duration -= Time.deltaTime;
            roundTimeTxt.text = duration.ToString("F2");
            yield return null;
        }

        roundTimeTxt.text = "0";

        //Cuando acaba el tiempo, si es el servidor, envía el mensaje de que caigan los tiles
        if(IsServer == true)
        {
            FallTilesRpc();
            //Reducir el tiempo para la ronda siguiente
            roundDuration -= .2f;
            roundDuration = Mathf.Clamp(roundDuration, .5f, 10);
            //Espera el tiempo entre rondas y empieza la siguiente
            yield return new WaitForSecondsRealtime(timeBetweenRounds);
        }
    }
}
